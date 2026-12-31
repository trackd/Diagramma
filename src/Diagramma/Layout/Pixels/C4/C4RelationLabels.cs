using System.Numerics;
using System.Runtime.InteropServices;

namespace Diagramma.Layout.Pixels.C4;

/// <summary>
/// Where each C4 relation's label goes, as Mermaid 13 places its tags (diagram-c4 layout/labels.ts): on its own line, or beside
/// it where it runs close to another between the same two boxes, slid to a spot clear of the elements, boundary titles and
/// frames, arrowheads, other lines and labels before it, else a step further from the line. A label does not float far off to
/// clear a frame. An authored offset is tried first, where the label stays clearly nearer to its own line than to any
/// other: it was chosen for Mermaid's own arrangement.
/// The comparisons are counted: once the budget is spent, a label tries only the places along and just beside its line,
/// still clear of the elements, titles and labels where one of them is. A place is tested only against what lies near it, as
/// a grid of cells over the drawing finds it; the budget is still counted as if against everything.
/// </summary>
internal sealed class C4RelationLabels {
    internal const int WorkBudget = 4_000_000;

    internal const float Clear = 6;
    private const float Arrow = 10, Beside = 2, LeanSlack = 14, LabelGap = 4;
    // Shares of the label's area that another line through it and each label's depth away from its line cost.
    private const float LineCost = 0.5f, AwayCost = 0.25f;
    private const int Steps = 8, FineSplit = 4;
    private static ReadOnlySpan<float> Slides => [0.5f, 0.4f, 0.6f, 0.3f, 0.7f, 0.2f, 0.8f];
    private static ReadOnlySpan<float> FineSlides => [0.5f, 0.45f, 0.55f, 0.4f, 0.6f, 0.35f, 0.65f, 0.3f, 0.7f, 0.25f, 0.75f, 0.2f, 0.8f];

    /// <summary>The end of its line a label keeps to when the lines beside it are closer than a label.</summary>
    internal enum Stagger { None, Start, End }

    private readonly List<(Vector2 Min, Vector2 Max)> _blocked = [], _heads = [], _placed = [], _borders = [];
    private readonly List<(Vector2 From, Vector2 To, int Owner)> _lines = [];
    private int _work;
    // The cells over the elements and titles; over the arrowheads; over the lines; over the frames; and over the labels placed.
    private Scratch? _near;

    /// <summary>The grids and the candidates' buffer, kept for the next drawing on this thread.</summary>
    private sealed class Scratch {
        internal readonly C4SpatialGrid Blocked = new(), Heads = new(), Lines = new(), Borders = new(), Placed = new();
        internal int[] Found = new int[64];
    }

    [ThreadStatic] private static Scratch? t_scratch;

    internal bool Spent => _work >= WorkBudget;

    private void Charge(int comparisons) => _work = (int)Math.Min(WorkBudget, (long)_work + comparisons);

    /// <summary>An element, which no label may cover nor come close to.</summary>
    internal void Block(Vector2 min, Vector2 max) => _blocked.Add((min - new Vector2(Clear), max + new Vector2(Clear)));

    /// <summary>A boundary title, which no label may cover.</summary>
    internal void Title(Vector2 min, Vector2 max) => _blocked.Add((min, max));

    /// <summary>A boundary's frame: a strip along each of its sides, which a label covers only when it would have to leave its line otherwise.</summary>
    internal void Border(Vector2 min, Vector2 max) {
        var room = new Vector2(Clear);
        _borders.Add((min - room, new Vector2(max.X, min.Y) + room));
        _borders.Add((new Vector2(min.X, max.Y) - room, max + room));
        _borders.Add((new(min.X - Clear, min.Y + Clear), new(min.X + Clear, max.Y - Clear)));
        _borders.Add((new(max.X - Clear, min.Y + Clear), new(max.X + Clear, max.Y - Clear)));
    }

    internal void Line(int owner, List<Vector2> points, bool startArrow, bool endArrow) {
        for (int i = 1; i < points.Count; i++)
            _lines.Add((points[i - 1], points[i], owner));
        if (startArrow)
            _heads.Add(Head(points[0]));
        if (endArrow)
            _heads.Add(Head(points[^1]));
    }

    private static (Vector2 Min, Vector2 Max) Head(Vector2 tip) => (tip - new Vector2(Arrow), tip + new Vector2(Arrow));

    /// <summary>The best place found so far, with the frames to keep off or without them, and whether one more is worth a try.</summary>
    private struct Judge(Vector2 start) {
        internal Vector2 Best = start;
        internal float Worst = float.PositiveInfinity, Least = float.PositiveInfinity;
        internal bool Crossed, Clear, Shut;
        internal readonly bool Taking => !Shut && !Clear;
        internal readonly bool Crowded => Worst > 0 || Crossed;

        internal void Offer(Vector2 center, float bad, bool crossed, float cost) {
            if (!Taking || Past(bad, Worst))
                return;
            if (bad < Worst || cost < Least)
                (Best, Worst, Least, Crossed) = (center, bad, cost, crossed);
            Clear = bad == 0 && cost == 0;
        }

        /// <summary>Ends the steps away from the line once the next costs more than the best place.</summary>
        internal void Step(float cost) => Shut |= Worst == 0 && cost >= Least;
    }

    /// <summary>The label's centre; <paramref name="spaced"/> keeps it on a line that has a label's room from the next.</summary>
    internal Vector2 Place(int owner, in C4Router.Path path, Vector2 size, Vector2 offset, bool spaced, Stagger stagger, bool startArrow, bool endArrow) {
        WorkWatch.Check();
        Scratch grids = _near ??= Index();
        Vector2 from = path.From, to = path.To;
        // A loop's label stands beside its middle, up or down from there at most.
        if (path.Gap > 0)
            from = to = Between.Lerp(from, to, 0.5f) + (path.Side * path.Gap);
        Vector2 along = to - from, half = size / 2;
        bool loop = path.Gap > 0;
        float length = along.Length(), area = size.X * size.Y;
        Vector2 side = spaced ? default : path.Side;
        float aside = side == default ? 0 : (MathF.Abs(side.X) * half.X) + (MathF.Abs(side.Y) * half.Y) + Beside;
        if (path.Lean > 0)
            aside = Math.Clamp(aside - LeanSlack, 0, path.Lean);
        Vector2 online = side * aside, middle = Between.Lerp(from, to, 0.5f) + online;
        float gap = 0; // Between this label and those before it.
        List<Vector2> points = path.Points;
        // Its own arrowheads, at the ends that have one.
        (Vector2 Min, Vector2 Max) first = startArrow ? Head(points[0]) : default;
        (Vector2 Min, Vector2 Max) last = endArrow ? Head(points[^1]) : default;
        if (offset == default && stagger != Stagger.None && length > 0) {
            float end = (Arrow + Clear + 1 + (((MathF.Abs(along.X) * size.X) + (MathF.Abs(along.Y) * size.Y)) / length / 2)) / length;
            Vector2 spot = Between.Lerp(from, to, stagger == Stagger.Start ? end : 1 - end);
            if (end <= 0.5f && Bad(spot, 0) == 0 && Frames(spot) == 0 && Cost(spot, out _) == 0)
                return Put(spot);
        }
        // The best place clear of the frames, and the best were they not there.
        Judge off = new(middle), over = new(middle) { Shut = _borders.Count == 0 };
        Vector2 normal = length > 0 ? new(-along.Y / length, along.X / length) : new(0, 1);
        float near = (MathF.Abs(normal.X) * half.X) + (MathF.Abs(normal.Y) * half.Y) + Beside, depth = (MathF.Abs(normal.X) * size.X) + (MathF.Abs(normal.Y) * size.Y);
        // Once the budget is spent, only the coarse places.
        if (!Search(Slides, 1) && !Spent) {
            (off.Shut, over.Shut) = (false, _borders.Count == 0);
            Search(FineSlides, FineSplit);
        }
        // A label does not float far off to clear a frame.
        bool across = _borders.Count > 0 && !over.Crowded && off.Best != over.Best
            && (off.Crowded || FromLine(off.Best) > FromLine(over.Best) + (MathF.Min(size.X, size.Y) / 2));
        Vector2 found = across ? over.Best : off.Best;
        // Mermaid 13 lets labels touch. One moves along its line, a little apart from those before it, where it is as clear there.
        if (!across && !off.Crowded && length > 0 && !Spent) {
            gap = LabelGap - 0.01f;
            float least = Cost(found, out _);
            for (int nudge = 0; nudge <= LabelGap * 2 && Bad(found, 0) > 0; nudge++) {
                Vector2 apart = off.Best + (along / length * ((nudge + 1) / 2 * ((nudge & 1) == 0 ? 1 : -1)));
                if (Bad(apart, 0) == 0 && Frames(apart) == 0 && Cost(apart, out _) <= least)
                    found = apart;
            }
        }
        return Put(found);

        Vector2 Put(Vector2 center) {
            grids.Placed.Box(_placed.Count, center - half, center + half);
            _placed.Add((center - half, center + half));
            return center;
        }

        // Tries the places on the line, then beside it, a step further out each time; true when both have a clear one.
        bool Search(ReadOnlySpan<float> slides, int split) {
            if (OnLine(slides) || (split == 1 && !Spent && OnLine(FineSlides)))
                return true;
            for (int k = 0; k < Steps * split; k++) {
                float away = (float)k / split, start = away * AwayCost * area;
                off.Step(start);
                over.Step(start);
                if (!off.Taking && !over.Taking)
                    break;
                Vector2 apart = normal * (near + (away * depth));
                if (Try(slides, apart, start) || Try(slides, -apart, start))
                    return true;
            }
            return false;
        }

        // An authored offset moves the label from its place on the line, wherever it slides.
        bool OnLine(ReadOnlySpan<float> slides) {
            return (offset != default && Try(slides, online + offset, 0, authored: true)) || Try(slides, online, 0) || (side != default && Try(slides, default, 0));
        }

        // Tries the places along the line; true when neither search takes any more.
        bool Try(ReadOnlySpan<float> slides, Vector2 apart, float start, bool authored = false) {
            foreach (float slide in slides) {
                Vector2 center = Between.Lerp(from, to, slide) + apart;
                float worst = MathF.Max(off.Taking ? off.Worst : 0, over.Taking ? over.Worst : 0), bad = Bad(center, worst);
                if (Past(bad, worst) || (authored && !ByItsLine(center)))
                    continue;
                float framed = off.Taking && !Past(bad, off.Worst) ? bad + Frames(center) : float.PositiveInfinity;
                float cost = float.PositiveInfinity;
                bool crossed = false;
                if (bad == 0 && (over.Taking || framed == 0))
                    cost = start + Cost(center, out crossed);
                over.Offer(center, bad, crossed, cost);
                off.Offer(center, framed, framed == 0 && crossed, framed == 0 ? cost : float.PositiveInfinity);
                if (!off.Taking && !over.Taking)
                    return true;
            }
            return false;
        }

        // How much the label covers of what it must not: elements, titles, labels placed before it and its own arrowheads. The
        // sum only grows, so it stops once it is past the worst place so far (or past 0 when that is all that is asked): what it
        // returns then is past it too.
        float Bad(Vector2 center, float worst) {
            Vector2 min = center - half, max = center + half;
            Charge(_blocked.Count + _placed.Count + 2);
            float bad = Covered(grids.Blocked, CollectionsMarshal.AsSpan(_blocked), min, max, 0, worst, ref grids.Found);
            if (Past(bad, worst))
                return bad;
            bad += Covered(grids.Placed, CollectionsMarshal.AsSpan(_placed), min - new Vector2(gap), max + new Vector2(gap), bad, worst, ref grids.Found);
            return Past(bad, worst) ? bad : bad + Covered([first, last], min, max);
        }

        // How much it covers of the boundary frames.
        float Frames(Vector2 center) {
            if (_borders.Count == 0)
                return 0;
            Charge(_borders.Count);
            return Covered(grids.Borders, CollectionsMarshal.AsSpan(_borders), center - half, center + half, 0, float.PositiveInfinity, ref grids.Found);
        }

        // What it should rather not: other relations' lines and arrowheads, and the curve of its own loop.
        float Cost(Vector2 center, out bool crossed) {
            Vector2 min = center - half, max = center + half;
            Charge(_lines.Count + _heads.Count);
            int lines = 0;
            bool onLoop = false;
            foreach (int item in grids.Lines.Over(min, max)) {
                (Vector2 From, Vector2 To, int Owner) line = _lines[item];
                if ((line.Owner == owner && (!loop || onLoop)) || !PixelRoutes.Crosses(line.From, line.To, min, max))
                    continue;
                onLoop |= line.Owner == owner;
                lines++;
            }
            crossed = lines > 0;
            return Covered(grids.Heads, CollectionsMarshal.AsSpan(_heads), min, max, 0, float.PositiveInfinity, ref grids.Found) + (lines * LineCost * area);
        }

        float FromLine(Vector2 point) {
            float apart = float.PositiveInfinity;
            for (int i = 1; i < points.Count; i++)
                apart = MathF.Min(apart, Apart(point, points[i - 1], points[i]));
            return apart;
        }

        bool ByItsLine(Vector2 point) {
            float own = float.PositiveInfinity, other = float.PositiveInfinity;
            Charge(_lines.Count);
            foreach ((Vector2 From, Vector2 To, int Owner) line in _lines) {
                float apart = Apart(point, line.From, line.To);
                if (line.Owner == owner)
                    own = MathF.Min(own, apart);
                else
                    other = MathF.Min(other, apart);
            }
            return other >= own * 2;
        }
    }

    /// <summary>How far a point lies from a stretch.</summary>
    private static float Apart(Vector2 point, Vector2 from, Vector2 to) {
        Vector2 way = to - from;
        float squared = way.LengthSquared(), at = squared > 0 ? Math.Clamp(Vector2.Dot(point - from, way) / squared, 0, 1) : 0;
        return Vector2.Distance(point, from + (way * at));
    }

    /// <summary>
    /// The grids over what is known before the first label: the elements and titles in one, and the arrowheads in another, so that
    /// a crowd of arrowheads at a busy element is not walked for the elements nor the elements for the arrowheads; the lines
    /// in another and the frames in one more; and an empty one for the labels, over the same ground.
    /// </summary>
    private Scratch Index() {
        Scratch near = t_scratch ?? new();
        t_scratch = null;
        Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity), sizes = default;
        foreach ((Vector2 Min, Vector2 Max) box in _blocked) {
            (min, max) = (Vector2.Min(min, box.Min), Vector2.Max(max, box.Max));
            sizes += Vector2.Abs(box.Max - box.Min);
        }
        foreach ((Vector2 From, Vector2 To, int Owner) line in _lines)
            (min, max) = (Vector2.Min(min, Vector2.Min(line.From, line.To)), Vector2.Max(max, Vector2.Max(line.From, line.To)));
        foreach ((Vector2 Min, Vector2 Max) box in _borders)
            (min, max) = (Vector2.Min(min, box.Min), Vector2.Max(max, box.Max));
        // Cells about as wide as an element, which is about as wide as a label.
        float size = Math.Clamp(_blocked.Count > 0 ? (sizes.X + sizes.Y) / (2 * _blocked.Count) : 0, 32, 512);
        near.Blocked.Reset(min, max, size, _blocked.Count);
        for (int i = 0; i < _blocked.Count; i++)
            near.Blocked.Box(i, _blocked[i].Min, _blocked[i].Max);
        near.Heads.Reset(min, max, size, _heads.Count);
        for (int i = 0; i < _heads.Count; i++)
            near.Heads.Box(i, _heads[i].Min, _heads[i].Max);
        near.Lines.Reset(min, max, size, _lines.Count);
        // A long line passes many cells: room for all of them at once, rather than growing step by step.
        int entries = 0;
        foreach ((Vector2 From, Vector2 To, int Owner) line in _lines)
            entries += near.Lines.Cells(line.From, line.To);
        near.Lines.Reserve(entries, _lines.Count);
        for (int i = 0; i < _lines.Count; i++)
            near.Lines.Stretch(i, _lines[i].From, _lines[i].To);
        near.Borders.Reset(min, max, size, _borders.Count);
        for (int i = 0; i < _borders.Count; i++)
            near.Borders.Box(i, _borders[i].Min, _borders[i].Max);
        // The elements, arrowheads, lines and frames take no more entries: their cells are read in a row from here on.
        near.Blocked.Pack();
        near.Heads.Pack();
        near.Lines.Pack();
        near.Borders.Pack();
        near.Placed.Reset(min, max, size, 0);
        return near;
    }

    /// <summary>Hands the grids back for the next drawing on this thread.</summary>
    internal void Release() {
        if (_near is { } near)
            t_scratch = near;
        _near = null;
    }

    /// <summary>Whether a sum of covered areas is past the worst so far: more, or as much and more than nothing.</summary>
    private static bool Past(float bad, float worst) => bad > worst || (bad >= worst && bad > 0);

    /// <summary>
    /// What <see cref="Covered(ReadOnlySpan{ValueTuple{Vector2, Vector2}}, Vector2, Vector2)"/> sums over every box: the boxes of
    /// the grid that the box covers, added in their order so that the sum is the same. It stops
    /// once <paramref name="before"/> plus the sum so far is past <paramref name="worst"/>.
    /// </summary>
    private static float Covered(C4SpatialGrid grid, ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes, Vector2 min, Vector2 max, float before, float worst, ref int[] found) {
        int kept = 0;
        foreach (int index in grid.Over(min, max)) {
            ref readonly (Vector2 Min, Vector2 Max) box = ref boxes[index];
            Vector2 shared = Vector2.Min(max, box.Max) - Vector2.Max(min, box.Min);
            if (!(shared.X > 0 && shared.Y > 0))
                continue;
            if (kept == found.Length)
                Array.Resize(ref found, found.Length * 2);
            found[kept++] = index;
        }
        Span<int> items = found.AsSpan(0, kept);
        items.Sort();
        float area = 0;
        foreach (int item in items) {
            ref readonly (Vector2 Min, Vector2 Max) box = ref boxes[item];
            Vector2 shared = Vector2.Min(max, box.Max) - Vector2.Max(min, box.Min);
            area += shared.X * shared.Y;
            if (Past(before + area, worst))
                break;
        }
        return area;
    }

    private static float Covered(ReadOnlySpan<(Vector2 Min, Vector2 Max)> boxes, Vector2 min, Vector2 max) {
        float area = 0;
        foreach ((Vector2 Min, Vector2 Max) box in boxes) {
            Vector2 shared = Vector2.Min(max, box.Max) - Vector2.Max(min, box.Min);
            if (shared.X > 0 && shared.Y > 0)
                area += shared.X * shared.Y;
        }
        return area;
    }
}
