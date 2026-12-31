using System.Numerics;
using System.Runtime.Intrinsics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>
/// How a graph's edges run (Mermaid 13's `curveRouting`, shared/src/svg/route.ts): from bend to bend, in curves along the flow, or
/// at right angles.
/// </summary>
internal enum EdgeRouting : byte { Straight, Curved, Stepped }

/// <summary>
/// The parts of Mermaid 13's layered routing (packages/core/src/layout/layered/layered.ts) that <see
/// cref="LayeredGraph.Stepped"/> routes with. Each takes plain numbers, so it knows nothing of the graph.
/// </summary>
internal static class OrthogonalRoutes {
    /// <summary>Mermaid 13's <c>portPitch</c>: the room between two ends on one side.</summary>
    internal const float PortPitch = 16;
    /// <summary>Mermaid 13's <c>headRoom</c>: the room of an arrowhead beside a track (core/src/layout/units.ts).</summary>
    internal const float HeadRoom = 7;
    /// <summary>Mermaid 13's <c>leanClear</c>: how far from a side's middle an end that cannot run straight stays clear of its corners.</summary>
    private const float LeanClear = 40;
    /// <summary>Mermaid 13's <c>IN_LINE</c>.</summary>
    internal const float InLine = 0.5f;
    /// <summary>Boxes placed side by side leave a line between them exactly its room, or by rounding a hair less: how much still counts as room.</summary>
    internal const float Rounding = 0.01f;
    /// <summary>Mermaid 13's <c>trackPitch</c>: the room between two turns that share a gap.</summary>
    internal const float TrackPitch = 10;
    /// <summary>Mermaid 13's <c>minPitch</c>: below this room between ends, ends that go the same way first close up, then share a place.</summary>
    internal const float MinPitch = 8;
    /// <summary>Mermaid 13's <c>trackMargin</c> and <c>trackSpread</c>: a gap's room above and below its tracks, and their widest pitch.</summary>
    internal const float TrackMargin = 18, TrackSpread = 14;
    /// <summary>Mermaid 13's <c>MAX_WEIGHED</c>: a gap with more pieces than this takes the plain order.</summary>
    private const int MaxWeighed = 400;
    /// <summary>Mermaid 13's <c>CORNER</c>: how far edge ends keep from each end of a flat side.</summary>
    internal const float SideCorner = 12;

    /// <summary>
    /// How much of a side edge ends spread along, across a downward flow (X) and a sideways one (Y): Mermaid 13's
    /// per-shape <c>span</c> (shared/src/shapes/basic.ts and extended.ts), for every type routed at right angles.
    /// </summary>
    internal static Vector2 SideSpans(ShapeKind shape, float width, float height) => shape switch {
        ShapeKind.Cluster => new(width, height),
        ShapeKind.Stadium => new(width - height, height * 0.6f),
        ShapeKind.Cylinder or PixelShapes.Mermaid13Cylinder => new(width * 0.6f, height - (2 * SideCorner) - 12),
        PixelShapes.LinedCylinder or PixelShapes.Mermaid13LinedCylinder => new(width * 0.6f, height - (2 * SideCorner) - 20),
        PixelShapes.HorizontalCylinder => new(width - (2 * SideCorner), height * 0.6f),
        ShapeKind.Circle or ShapeKind.DoubleCircle or ShapeKind.Decision or ShapeKind.InitialState or ShapeKind.FinalState
            or PixelShapes.Ellipse or PixelShapes.SmallCircle or PixelShapes.CrossedCircle or PixelShapes.Choice or PixelShapes.Bolt
            or PixelShapes.Bang or PixelShapes.Mermaid13Bang or PixelShapes.Cloud => new(width * 0.6f, height * 0.6f),
        ShapeKind.Hexagon or PixelShapes.Mermaid13Hexagon => new(width - (height / 2) - SideCorner, height * 0.5f),
        // The slanted shapes' flatAcross(H / 4).
        ShapeKind.Parallelogram or ShapeKind.ParallelogramAlternate or ShapeKind.Trapezoid or ShapeKind.TrapezoidAlternate
            or (>= PixelShapes.Mermaid13LeanRight and <= PixelShapes.Mermaid13TrapezoidAlternate) => new(width - (height / 2) - (2 * SideCorner), height - (2 * SideCorner)),
        PixelShapes.Bucket => new(width - (height / 3) - (2 * SideCorner), height - (2 * SideCorner)),
        PixelShapes.StackedRectangle => new(width - (2 * SideCorner) - 10, height - (2 * SideCorner) - 10),
        PixelShapes.StackedDocument => new(width - (2 * SideCorner) - 20, height - (2 * SideCorner) - 20),
        PixelShapes.Person => PixelShapes.PersonSpans(new(width, height)),
        // Small shapes keep 4 clear at each end.
        ShapeKind.ForkState or ShapeKind.JoinState or PixelShapes.Hourglass => new(width - 8, height - 8),
        PixelShapes.Anchor => default,
        _ => new(width - (2 * SideCorner), height - (2 * SideCorner)),
    };

    /// <summary>
    /// How much of a side a line may end on where it then runs straight (<see cref="LayeredGraph"/>, Straight.cs): a cylinder's rim is
    /// nearly flat up to its corners, though the ends on it otherwise keep to <see cref="SideSpans"/>; 0 on any other shape.
    /// </summary>
    internal static float StraightSpan(ShapeKind shape, float width) => shape is ShapeKind.Cylinder or PixelShapes.Mermaid13Cylinder
        or PixelShapes.LinedCylinder or PixelShapes.Mermaid13LinedCylinder ? width - (2 * SideCorner) : 0;

    /// <summary>
    /// How much of a side ends with a mark may take, as <see cref="SideSpans"/>, where they do not fit in its span: most of a side
    /// that narrows towards its ends; 0 on a shape that has no more to give.
    /// </summary>
    internal static Vector2 SideReaches(ShapeKind shape, float width, float height) => shape switch {
        ShapeKind.Circle or ShapeKind.DoubleCircle or ShapeKind.Decision or PixelShapes.Ellipse => new(width * Reach, height * Reach),
        ShapeKind.Stadium or ShapeKind.Hexagon or PixelShapes.Mermaid13Hexagon or ShapeKind.Parallelogram or ShapeKind.ParallelogramAlternate
            or ShapeKind.Trapezoid or ShapeKind.TrapezoidAlternate or (>= PixelShapes.Mermaid13LeanRight and <= PixelShapes.Mermaid13TrapezoidAlternate) => new(0, height * Reach),
        ShapeKind.Cylinder or PixelShapes.LinedCylinder or PixelShapes.Mermaid13Cylinder or PixelShapes.Mermaid13LinedCylinder => new(width * Reach, 0),
        _ => default,
    };

    /// <summary>
    /// The part of a narrowing side in <see cref="SideReaches"/>, the room between two ends of which one has a mark (a mark is
    /// 11 px across), and the least that still tells their lines apart.
    /// </summary>
    private const float Reach = 0.88f, MarkPitch = 11, LeastMarkPitch = 5;

    /// <summary>
    /// Parts the ends of a side with marks that <see cref="SideEnds"/> brought closer than <see cref="MinPitch"/>, within
    /// <paramref name="reach"/>, two ends without a mark by half as much: Mermaid 13 draws such ends into one point, their
    /// marks on top of each other. Returns the room the ends take in all, as it was where nothing changes.
    /// </summary>
    internal static float PartMarks(ReadOnlySpan<bool> marked, float reach, Span<float> room, float total) {
        float shares = 0, rest = 0;
        bool covered = false;
        for (int k = 1; k < room.Length; k++) {
            float share = Share(marked, k);
            if (room[k] < (share * MinPitch) - 0.01f) {
                shares += share;
                covered |= share == 1;
            }
            else {
                rest += room[k];
            }
        }
        if (!covered)
            return total;
        float pitch = MathF.Min(MarkPitch, (reach - rest) / shares);
        if (pitch < LeastMarkPitch)
            return total;
        total = rest;
        for (int k = 1; k < room.Length; k++) {
            float share = Share(marked, k);
            if (room[k] < (share * MinPitch) - 0.01f)
                total += room[k] = MathF.Max(room[k], share * pitch);
        }
        return total;

        static float Share(ReadOnlySpan<bool> marked, int k) {
            return marked[k] || marked[k - 1] ? 1 : 0.5f;
        }
    }

    /// <summary>What an edge end does on its side (Mermaid 13's <c>End</c>): leaves the box, or arrives at it.</summary>
    internal enum EndKind : byte { Leaves = 1, Arrives = 2 }

    /// <summary>
    /// Mermaid 13's <c>sideEnds</c>: the room before each end on a side of <paramref name="span"/>, in order along it
    /// (the first none), <paramref name="portPitch"/> apart at most. Where that would leave less than <see cref="MinPitch"/>
    /// between them, ends next to each other that both leave first take half the room, and then ends next to each other
    /// that go the same way share one place, so that a fan leaves or reaches its box as one line and splits on its
    /// track. Returns the room the ends take in all.
    /// </summary>
    internal static float SideEnds(ReadOnlySpan<EndKind> kinds, float span, Span<float> room, float portPitch = PortPitch) {
        room.Clear();
        if (kinds.Length < 2 || span <= 0)
            return 0;
        float total = Fill(kinds, room, 0);
        if (span / total < MinPitch)
            total = Fill(kinds, room, 1);
        if (span / total < MinPitch)
            total = Fill(kinds, room, 2);
        if (total == 0)
            return 0;
        float pitch = MathF.Min(portPitch, span / total);
        for (int k = 1; k < room.Length; k++)
            room[k] *= pitch;
        return total * pitch;

        static float Fill(ReadOnlySpan<EndKind> kinds, Span<float> room, int tight) {
            float total = 0;
            for (int k = 1; k < kinds.Length; k++) {
                bool same = kinds[k] == kinds[k - 1];
                room[k] = tight switch {
                    0 => 1,
                    1 => same && kinds[k] == EndKind.Leaves ? 0.5f : 1,
                    _ => same ? 0 : 1,
                };
                total += room[k];
            }
            return total;
        }
    }

    /// <summary>The ends' offsets from the side's middle, from <see cref="SideEnds"/>' room: centred on it.</summary>
    internal static void Place(ReadOnlySpan<float> room, float total, Span<float> offsets) {
        float at = -total / 2;
        for (int k = 0; k < room.Length; k++) {
            at += room[k];
            offsets[k] = at;
        }
    }

    /// <summary>
    /// Mermaid 13's <c>wanted</c> in <c>settle</c>, from the middle <paramref name="x"/> of a side of
    /// <paramref name="span"/>: where an end should be to reach <paramref name="point"/>, the next point its edge comes
    /// to. When that point is on a side that may move, <paramref name="middle"/> and <paramref name="width"/> are that
    /// side's; else <paramref name="width"/> is 0. Once the other end has its place (<paramref name="again"/>), this
    /// end comes into line with it if it can; two sides with no part in line lean towards each other.
    /// </summary>
    internal static float Wanted(float x, float span, float point, float middle, float width, bool again) {
        if (again && MathF.Abs(point - x) <= (span / 2) + InLine)
            return Math.Clamp(point - x, -span / 2, span / 2);
        if (width <= 0) {
            middle = point;
            width = 0;
        }
        float low = MathF.Max(x - (span / 2), middle - (width / 2)), high = MathF.Min(x + (span / 2), middle + (width / 2));
        if (low > high + InLine) {
            float lean = MathF.Max(0, (span / 2) - LeanClear);
            return Math.Clamp(point - x, -lean, lean);
        }
        float place = width + span > 0 ? ((x * width) + (middle * span)) / (width + span) : x;
        return MathF.Max(low, MathF.Min(high, place)) - x;
    }

    /// <summary>
    /// Mermaid 13's <c>choose</c> in <c>alignLabels</c>: where a label or bend at <paramref name="at"/> goes between <paramref
    /// name="low"/> and <paramref name="high"/>: in line with the end of its edge that has fewer ends beside it, or the nearer of
    /// two alike, else with the other, else as near the first as it can.
    /// </summary>
    internal static float LineUp(float at, (float At, int Beside) up, (float At, int Beside) down, float low, float high) {
        bool upFirst = up.Beside != down.Beside ? up.Beside < down.Beside : MathF.Abs(up.At - at) <= MathF.Abs(down.At - at);
        (float first, float second) = upFirst ? (up.At, down.At) : (down.At, up.At);
        high = MathF.Max(low, high);
        return Fits(first) ? first : Fits(second) ? second : Math.Clamp(first, low, high);

        bool Fits(float place) {
            return place >= low - Rounding && place <= high + Rounding;
        }
    }

    /// <summary>
    /// The isotonic fit of Mermaid 13's <c>settle</c> for one run of ends: each as near its <paramref name="wanted"/>
    /// place as it can be, keeping their order and the <paramref name="room"/> between them and staying within
    /// <paramref name="low"/>..<paramref name="high"/>; ends that share a place stay together. Writes
    /// <paramref name="offsets"/>; returns how many moved. <paramref name="sum"/> and <paramref name="count"/> are
    /// scratch as long as the run.
    /// </summary>
    internal static int Fit(ReadOnlySpan<float> wanted, ReadOnlySpan<float> room, float low, float high, Span<float> offsets, Span<float> sum, Span<float> count) {
        int blocks = 0;
        float before = 0;
        for (int j = 0; j < wanted.Length; j++) {
            if (j > 0)
                before += room[j];
            sum[blocks] = wanted[j] - before;
            count[blocks] = 1;
            blocks++;
            bool together = j > 0 && room[j] == 0;
            while (blocks > 1 && (together || sum[blocks - 2] / count[blocks - 2] > sum[blocks - 1] / count[blocks - 1])) {
                together = false;
                sum[blocks - 2] += sum[blocks - 1];
                count[blocks - 2] += count[blocks - 1];
                blocks--;
            }
        }
        float total = before;
        int moved = 0;
        before = 0;
        for (int b = 0, j = 0; b < blocks; b++) {
            float level = high - total < low ? (low + high - total) / 2 : Math.Clamp(sum[b] / count[b], low, high - total);
            for (int c = 0; c < count[b]; c++, j++) {
                if (j > 0)
                    before += room[j];
                if (MathF.Abs(offsets[j] - level - before) > 0.01f)
                    moved++;
                offsets[j] = level + before;
            }
        }
        return moved;
    }

    /// <summary>Mermaid 13's <c>levelMargin</c> and <c>levelPitch</c>: the room between a rank and the nearest level of its gap, and between two levels.</summary>
    internal const float LevelMargin = 28, LevelPitch = 12;
    /// <summary>Mermaid 13's <c>LEVEL_WIDE</c>: a curve that runs more than this many times as far across as its gap is high may turn onto a level.</summary>
    internal const float LevelWide = 2;
    /// <summary>Mermaid 13's <c>levelLead</c>, <c>levelClear</c> and <c>levelTouch</c>: what a plain curve keeps straight at each end, and how near another may come to a wide one and to any other.</summary>
    private const float LevelLead = 12, LevelClear = 8, LevelTouch = 4;
    /// <summary>Mermaid 13's <c>CROSSED_SLOPE</c>: how tall a gap whose curves mostly cross is made, as a part of how far its widest runs across.</summary>
    private const float CrossedSlope = 0.5f;

    /// <summary>How tall a gap must be for its levels, as <see cref="TrackRoom"/> is for tracks.</summary>
    internal static float LevelRoom(int levels) => levels == 0 ? 0 : (2 * LevelMargin) + ((levels - 1) * LevelPitch);

    /// <summary>Where level <paramref name="level"/> of a group of <paramref name="count"/> runs, about the middle of its gap.</summary>
    internal static float LevelAt(float top, float bottom, int count, int level) {
        float pitch = count > 1 ? MathF.Min(LevelPitch, MathF.Max(0, bottom - top - (2 * LevelMargin)) / (count - 1)) : 0;
        return ((top + bottom) / 2) + ((level - ((count - 1) / 2f)) * pitch);
    }

    /// <summary>
    /// How tall a gap must be for its tracks: <see cref="TrackMargin"/> from each rank, <see cref="TrackPitch"/> apart, and
    /// <paramref name="headRoom"/> more at each end that <paramref name="marked"/> names (1 the top, 2 the bottom), or <paramref name="top"/>
    /// and <paramref name="bottom"/> where that is more.
    /// </summary>
    internal static float TrackRoom(int tracks, int marked = 0, float headRoom = 0, float top = 0, float bottom = 0) =>
        tracks == 0 ? 0 : (2 * TrackMargin) + ((tracks - 1) * TrackPitch) + MathF.Max((marked & 1) * headRoom, top) + MathF.Max((marked >> 1) * headRoom, bottom);

    /// <summary>
    /// Where track <paramref name="track"/> of <paramref name="count"/> runs in a gap: about its middle, the first at the top, and
    /// <paramref name="headRoom"/> further from the ends that <paramref name="marked"/> names (Mermaid 13's <c>trackAt</c>), or
    /// <paramref name="topRoom"/> and <paramref name="bottomRoom"/> where that is more.
    /// </summary>
    internal static float TrackAt(float top, float bottom, int count, int track, int marked = 0, float headRoom = 0, float topRoom = 0, float bottomRoom = 0) {
        float min = top + TrackMargin + MathF.Max((marked & 1) * headRoom, topRoom), max = bottom - TrackMargin - MathF.Max((marked >> 1) * headRoom, bottomRoom);
        float pitch = count > 1 ? MathF.Min(TrackSpread, MathF.Max(0, max - min) / (count - 1)) : 0;
        float width = (count - 1) * pitch;
        return marked == 0 && topRoom == 0 && bottomRoom == 0 ? ((top + bottom) / 2) + ((track - ((count - 1) / 2f)) * pitch)
            : MathF.Max(min, MathF.Min(max - width, (top + bottom - width) / 2)) + (track * pitch);
    }

    /// <summary>
    /// Mermaid 13's <c>assignTracks</c> for one gap: gives each piece, which leaves the rank above at
    /// <c>from</c> and reaches the one below at <c>to</c>, a track (0 the top). Two pieces share a track only where
    /// they do not overlap across the flow, or leave from or reach the same point, as the branches of a tree do; which
    /// goes above the other is whichever makes them cross less. Returns how many tracks the gap has. Pieces of edges with
    /// <paramref name="held"/> ends keep half a track's width between them across the flow too, for those cannot slide apart.
    /// </summary>
    internal static int Tracks(ReadOnlySpan<float> from, ReadOnlySpan<float> to, Span<int> track, bool held = false) =>
        (t_tracks ??= new TrackScratch()).Lay(from, to, track, default, held ? TrackPitch / 2 : 0);

    /// <summary>
    /// Mermaid 13's <c>assignTracks</c> for one gap of curves, <paramref name="room"/> high: a piece is one plain S (track -1)
    /// unless it runs far across beside another such piece, or would pass too near one. Those turn onto a level each,
    /// numbered in <paramref name="track"/> from the first of the <paramref name="levels"/> of the pieces they have to do with,
    /// and the short pieces that could cross them get their place among them. Where the pieces cross each other more than they
    /// run alongside, all stay plain and <paramref name="tall"/> is how high the gap should be for them to cross clearly.
    /// Returns how many levels the gap needs room for.
    /// </summary>
    internal static int Levels(ReadOnlySpan<float> from, ReadOnlySpan<float> to, float room, Span<int> track, Span<int> levels, out float tall) =>
        (t_tracks ??= new TrackScratch()).LayLevels(from, to, room, track, levels, out tall);

    [ThreadStatic] private static TrackScratch? t_tracks;

    private sealed class TrackScratch {
        private float[] _from = [], _to = [], _lo = [], _hi = [];
        // Too many to weigh: the pieces' bounds, ends and tracks in the plain order, for the vector scan in Taken.
        private float[] _inLo = [], _inHi = [], _inFrom = [], _inTo = [];
        private int[] _inTrack = [];
        // _taken[t] == _mark: track t is taken by a piece the one being placed clashes with.
        private int[] _list = [], _waiting = [], _taken = [];
        private int _mark;
        private bool[] _placed = [];
        private int[] _afterStart = [], _afterList = [], _aboveStart = [], _aboveList = [], _clashStart = [], _clashList = [];
        private readonly List<(int Above, int Below)> _order = [];
        private readonly List<(int First, int Second)> _clashes = [];
        private readonly List<int> _sequence = [];

        // How near an end still counts as within a piece, and how far two pieces must share the way across to overlap.
        private float _near = InLine, _shared = InLine;

        private float Lo(int k) => _lo[k];
        private float Hi(int k) => _hi[k];
        private int Within(float x, int k) => x >= Lo(k) - _near && x <= Hi(k) + _near ? 1 : 0;
        private bool Mates(int a, int b) => MathF.Abs(_from[a] - _from[b]) < InLine || MathF.Abs(_to[a] - _to[b]) < InLine;
        private bool Overlap(int a, int b) => Lo(a) < Hi(b) - _shared && Lo(b) < Hi(a) - _shared;
        private bool Clash(int a, int b) => Overlap(a, b) && !Mates(a, b);
        private bool Meet(int a, int b) => Overlap(a, b) || Within(_to[a], b) + Within(_from[b], a) + Within(_to[b], a) + Within(_from[a], b) > 0;
        // How often a and b cross with a on the higher track: a's way down through b, and b's way down to itself through a.
        private int Crossings(int a, int b) => Within(_to[a], b) + Within(_from[b], a);

        // Whether a on the higher track reaches the rank below beside where b leaves the one above, too near to tell the two apart. Mermaid 13
        // leaves such a tie to the plain order, and then draws one along the other between their tracks.
        private int Alongside(int a, int b) => MathF.Abs(_to[a] - _from[b]) < 1 ? 1 : 0;

        private readonly struct ByReach(float[] from, float[] to) : IComparer<int> {
            public int Compare(int a, int b) {
                float loA = MathF.Min(from[a], to[a]), loB = MathF.Min(from[b], to[b]);
                int order = (MathF.Max(from[b], to[b]) - loB).CompareTo(MathF.Max(from[a], to[a]) - loA);
                if (order == 0)
                    order = loA.CompareTo(loB);
                return order != 0 ? order : a.CompareTo(b);
            }
        }

        private static void Grow<T>(ref T[] array, int size) {
            if (array.Length < size)
                array = new T[Math.Max(size, array.Length * 2)];
        }

        // Levels: the pieces that take one, those beside them, the ones laid at once, and two curves' sample points.
        private bool[] _level = [], _beside = [];
        private int[] _members = [], _memberTrack = [], _memberLevels = [], _group = [], _groupFirst = [], _groupLast = [];
        private float[] _memberFrom = [], _memberTo = [];
        private const int Samples = 16;
        private readonly Vector2[] _lineA = new Vector2[Samples + 1], _lineB = new Vector2[Samples + 1];

        internal int LayLevels(ReadOnlySpan<float> from, ReadOnlySpan<float> to, float room, Span<int> track, Span<int> levels, out float tall) {
            int count = from.Length;
            tall = 0;
            track.Fill(-1);
            levels.Clear();
            if (count is < 2 or > MaxWeighed)
                return 0;
            Grow(ref _level, count);
            Grow(ref _beside, count);
            Grow(ref _members, count);
            Span<bool> level = _level.AsSpan(0, count), beside = _beside.AsSpan(0, count);
            level.Clear();
            beside.Clear();
            int members = 0;
            for (int k = 0; k < count; k++) {
                if (Wide(from[k], to[k]))
                    _members[members++] = k;
            }
            // First those that run far across and have another such piece to be told apart from.
            if (members > 1) {
                LayMembers(from, to, members);
                for (int i = 0; i < members; i++)
                    level[_members[i]] = _memberLevels[i] > 1;
            }
            Take(from, to);
            // Then any two that would pass too near each other as plain curves.
            for (int a = 0; a < count; a++) {
                for (int b = a + 1; b < count; b++) {
                    if ((level[a] && level[b]) || !Clash(a, b) || (from[a] < to[a]) != (from[b] < to[b]))
                        continue;
                    if (Near(a, b, room, Wide(from[a], to[a]) || Wide(from[b], to[b]) ? LevelClear : LevelTouch))
                        level[a] = level[b] = true;
                }
            }
            if (!level.Contains(true))
                return 0;
            int crossing = 0, alongside = 0;
            for (int a = 0; a < count; a++) {
                for (int b = a + 1; b < count; b++) {
                    if (level[a] && level[b]) {
                        if (!Overlap(a, b))
                            continue;
                        if ((from[a] < to[a]) != (from[b] < to[b]))
                            crossing++;
                        else if (!Mates(a, b))
                            alongside++;
                    }
                    else if ((level[a] || level[b]) && Meet(a, b)) {
                        beside[a] = beside[b] = true;
                    }
                }
            }
            if (crossing > alongside) {
                for (int k = 0; k < count; k++)
                    tall = MathF.Max(tall, MathF.Abs(from[k] - to[k]) * CrossedSlope);
                return 0;
            }
            members = 0;
            for (int k = 0; k < count; k++) {
                if (level[k] || (beside[k] && !Wide(from[k], to[k])))
                    _members[members++] = k;
            }
            LayMembers(from, to, members);
            int most = 0;
            for (int i = 0; i < members; i++) {
                track[_members[i]] = _memberTrack[i];
                levels[_members[i]] = _memberLevels[i];
                most = Math.Max(most, _memberLevels[i]);
            }
            return most;

            bool Wide(float x, float y) {
                return MathF.Abs(x - y) > LevelWide * room;
            }
        }

        /// <summary>Reads the ends that <see cref="Clash"/> and the like compare.</summary>
        private void Take(ReadOnlySpan<float> from, ReadOnlySpan<float> to) {
            int count = from.Length;
            Grow(ref _from, count);
            Grow(ref _to, count);
            Grow(ref _lo, count);
            Grow(ref _hi, count);
            from.CopyTo(_from);
            to.CopyTo(_to);
            for (int i = 0; i < count; i++)
                (_lo[i], _hi[i]) = (MathF.Min(from[i], to[i]), MathF.Max(from[i], to[i]));
        }

        private void LayMembers(ReadOnlySpan<float> from, ReadOnlySpan<float> to, int count) {
            Grow(ref _memberFrom, count);
            Grow(ref _memberTo, count);
            Grow(ref _memberTrack, count);
            Grow(ref _memberLevels, count);
            for (int i = 0; i < count; i++)
                (_memberFrom[i], _memberTo[i]) = (from[_members[i]], to[_members[i]]);
            Lay(_memberFrom.AsSpan(0, count), _memberTo.AsSpan(0, count), _memberTrack.AsSpan(0, count), _memberLevels.AsSpan(0, count));
        }

        /// <summary>Whether two plain curves in a gap come nearer than <paramref name="limit"/>.</summary>
        private bool Near(int a, int b, float height, float limit) {
            float high = MathF.Max(height / 2, height - (2 * LevelLead));
            Sample(a, high, _lineA);
            Sample(b, high, _lineB);
            return Reaches(_lineA, _lineB, limit) || Reaches(_lineB, _lineA, limit);
        }

        private void Sample(int k, float high, Vector2[] line) {
            float run = _to[k] - _from[k], ease = Math.Clamp(4 * high / (MathF.Abs(run) is > 0 and var across ? across : 1), 0.25f, 0.5f);
            for (int i = 0; i <= Samples; i++) {
                float t = i / (float)Samples, u = 1 - t;
                line[i] = new(_from[k] + (run * t * t * (3 - (2 * t))), high * ((3 * ease * t * u * u) + (3 * (1 - ease) * t * t * u) + (t * t * t)));
            }
        }

        private static bool Reaches(Vector2[] points, Vector2[] line, float limit) {
            foreach (Vector2 point in points) {
                for (int j = 0; j < Samples; j++) {
                    Vector2 leg = line[j + 1] - line[j];
                    float t = Math.Clamp(Vector2.Dot(point - line[j], leg) / (leg.LengthSquared() is > 0 and var length ? length : 1), 0, 1);
                    if ((point - line[j] - (leg * t)).LengthSquared() < limit * limit)
                        return true;
                }
            }
            return false;
        }

        private int Group(int i) {
            while (_group[i] != i)
                i = _group[i] = _group[_group[i]];
            return i;
        }

        /// <summary>
        /// Lays the pieces out on tracks; with <paramref name="levels"/>, also counts for each the tracks that the pieces it has to do
        /// with take between them, and numbers its own from the first of those.
        /// </summary>
        internal int Lay(ReadOnlySpan<float> from, ReadOnlySpan<float> to, Span<int> track, Span<int> levels, float apart = 0) {
            int count = from.Length;
            (_near, _shared) = apart > 0 ? (apart, -apart) : (InLine, InLine);
            Take(from, to);
            Grow(ref _list, count);
            Grow(ref _waiting, count);
            Grow(ref _placed, count);
            if (!levels.IsEmpty) {
                Grow(ref _group, count);
                for (int i = 0; i < count; i++)
                    _group[i] = i;
            }
            // A piece takes at most one track more than those placed before it.
            if (_taken.Length < count + 1) {
                _taken = new int[Math.Max(count + 1, _taken.Length * 2)];
                _mark = 0;
            }
            // The plain order, kept where nothing says otherwise: the pieces that reach furthest first, so that those of one fan nest.
            Span<int> list = _list.AsSpan(0, count);
            for (int i = 0; i < count; i++)
                list[i] = i;
            // The order is total (ties go by index), so any sort gives it. A gap's few pieces are sorted here: Span.Sort boxes
            // a struct comparer.
            var byReach = new ByReach(_from, _to);
            if (count <= 32) {
                for (int i = 1; i < count; i++) {
                    int piece = list[i], at = i - 1;
                    for (; at >= 0 && byReach.Compare(list[at], piece) > 0; at--)
                        list[at + 1] = list[at];
                    list[at + 1] = piece;
                }
            }
            else {
                list.Sort(byReach);
            }
            _order.Clear();
            _clashes.Clear();
            _sequence.Clear();
            Span<int> waiting = _waiting.AsSpan(0, count);
            Span<bool> placed = _placed.AsSpan(0, count);
            waiting.Clear();
            placed.Clear();
            track.Fill(-1);
            bool weighed = count <= MaxWeighed;
            if (weighed) {
                for (int i = 0; i < count; i++) {
                    for (int j = i + 1; j < count; j++) {
                        int a = list[i], b = list[j];
                        if (Clash(a, b))
                            _clashes.Add((i, j));
                        if (!Meet(a, b))
                            continue;
                        if (!levels.IsEmpty)
                            _group[Group(a)] = Group(b);
                        int ab = Crossings(a, b), ba = Crossings(b, a);
                        if (ab == ba && levels.IsEmpty) {
                            ab = Alongside(a, b);
                            ba = Alongside(b, a);
                        }
                        if (ab == ba)
                            continue;
                        (int first, int second) = ab < ba ? (i, j) : (j, i);
                        _order.Add((first, second));
                        waiting[second]++;
                    }
                }
                Index(_order, count, ref _afterStart, ref _afterList, byFirst: true, twoWay: false);
                Index(_order, count, ref _aboveStart, ref _aboveList, byFirst: false, twoWay: false);
                Index(_clashes, count, ref _clashStart, ref _clashList, byFirst: true, twoWay: true);
                // A piece is placed once all that should be above it are; when none is free, the one with the fewest still waiting.
                for (int done = 0; done < count; done++) {
                    int pick = -1;
                    for (int i = 0; i < count; i++) {
                        if (placed[i])
                            continue;
                        if (pick < 0 || waiting[i] < waiting[pick])
                            pick = i;
                        if (waiting[i] == 0)
                            break;
                    }
                    placed[pick] = true;
                    _sequence.Add(pick);
                    for (int i = _afterStart[pick]; i < _afterStart[pick + 1]; i++)
                        waiting[_afterList[i]]--;
                }
            }
            else {
                Grow(ref _inLo, count);
                Grow(ref _inHi, count);
                Grow(ref _inFrom, count);
                Grow(ref _inTo, count);
                Grow(ref _inTrack, count);
                for (int i = 0; i < count; i++) {
                    _sequence.Add(i);
                    int k = list[i];
                    (_inLo[i], _inHi[i], _inFrom[i], _inTo[i]) = (_lo[k], _hi[k], _from[k], _to[k]);
                }
            }
            int rows = 0;
            foreach (int at in _sequence) {
                int k = list[at], t = 0;
                if (++_mark == int.MaxValue) {
                    Array.Clear(_taken);
                    _mark = 1;
                }
                if (weighed) {
                    for (int i = _aboveStart[at]; i < _aboveStart[at + 1]; i++)
                        t = Math.Max(t, track[list[_aboveList[i]]] + 1);
                    for (int i = _clashStart[at]; i < _clashStart[at + 1]; i++)
                        Take(track[list[_clashList[i]]]);
                }
                else {
                    // Too many to weigh: the lowest track no piece it clashes with has taken yet. The plain order is the
                    // sequence, so the pieces before this one are the first `at` in it.
                    TakeClashes(k, at);
                }
                while (t < _taken.Length && _taken[t] == _mark)
                    t++;
                track[k] = t;
                if (!weighed)
                    _inTrack[at] = t;
                rows = Math.Max(rows, t + 1);
            }
            if (!levels.IsEmpty) {
                Grow(ref _groupFirst, count);
                Grow(ref _groupLast, count);
                _groupFirst.AsSpan(0, count).Fill(rows);
                _groupLast.AsSpan(0, count).Fill(-1);
                for (int k = 0; k < count; k++) {
                    int group = Group(k);
                    _groupFirst[group] = Math.Min(_groupFirst[group], track[k]);
                    _groupLast[group] = Math.Max(_groupLast[group], track[k]);
                }
                for (int k = 0; k < count; k++) {
                    int group = Group(k);
                    levels[k] = _groupLast[group] - _groupFirst[group] + 1;
                    track[k] -= _groupFirst[group];
                }
            }
            return rows;
        }

        /// <summary>
        /// Takes the tracks of the first <paramref name="before"/> pieces in the plain order that clash with <paramref name="k"/>
        /// (<see cref="Clash"/>), eight at a time where the hardware can: the same comparisons of the same floats.
        /// </summary>
        private void TakeClashes(int k, int before) {
            float lo = _lo[k], hi = _hi[k], from = _from[k], to = _to[k], below = hi - _shared;
            int o = 0;
            if (Vector256.IsHardwareAccelerated) {
                Vector256<float> vLo = Vector256.Create(lo), vBelow = Vector256.Create(below), vFrom = Vector256.Create(from), vTo = Vector256.Create(to), vIn = Vector256.Create(InLine), vShared = Vector256.Create(_shared);
                for (; o + Vector256<float>.Count <= before; o += Vector256<float>.Count) {
                    Vector256<float> overlap = Vector256.LessThan(vLo, Vector256.LoadUnsafe(ref _inHi[0], (nuint)o) - vShared)
                        & Vector256.LessThan(Vector256.LoadUnsafe(ref _inLo[0], (nuint)o), vBelow);
                    if (overlap == Vector256<float>.Zero)
                        continue;
                    Vector256<float> mates = Vector256.LessThan(Vector256.Abs(vFrom - Vector256.LoadUnsafe(ref _inFrom[0], (nuint)o)), vIn)
                        | Vector256.LessThan(Vector256.Abs(vTo - Vector256.LoadUnsafe(ref _inTo[0], (nuint)o)), vIn);
                    for (uint lanes = Vector256.AndNot(overlap, mates).ExtractMostSignificantBits(); lanes != 0; lanes &= lanes - 1)
                        Take(_inTrack[o + BitOperations.TrailingZeroCount(lanes)]);
                }
            }
            for (; o < before; o++) {
                bool overlap = lo < _inHi[o] - _shared && _inLo[o] < below;
                if (overlap && !(MathF.Abs(from - _inFrom[o]) < InLine || MathF.Abs(to - _inTo[o]) < InLine))
                    Take(_inTrack[o]);
            }
        }

        // A clashing piece not placed yet has no track (-1).
        private void Take(int track) {
            if (track >= 0)
                _taken[track] = _mark;
        }

        // Lists pairs by piece: where each piece's list starts (one more entry closes the last) and the pieces in it.
        private static void Index(List<(int First, int Second)> pairs, int count, ref int[] start, ref int[] items, bool byFirst, bool twoWay) {
            int total = pairs.Count * (twoWay ? 2 : 1);
            Grow(ref start, count + 1);
            Grow(ref items, total);
            Span<int> at = start.AsSpan(0, count + 1);
            at.Clear();
            foreach ((int first, int second) in pairs) {
                at[byFirst ? first : second]++;
                if (twoWay)
                    at[second]++;
            }
            // Where each list ends, then filled from the back: each entry comes down to where its list starts.
            for (int i = 1; i < count; i++)
                at[i] += at[i - 1];
            at[count] = total;
            foreach ((int first, int second) in pairs) {
                if (twoWay) {
                    items[--at[first]] = second;
                    items[--at[second]] = first;
                }
                else {
                    items[--at[byFirst ? first : second]] = byFirst ? second : first;
                }
            }
        }
    }
}
