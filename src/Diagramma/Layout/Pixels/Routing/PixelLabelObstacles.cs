using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>Interrupts curves at label bounds without painting over the underlying fill.</summary>
internal static class PixelLabelObstacles {
    /// <summary>What cutting a curve needs, this thread's from one curve to the next.</summary>
    internal sealed class Scratch {
        /// <summary>The run of curve being gathered.</summary>
        internal readonly List<Vector2> Run = [];
        /// <summary>The boxes near the pieces being split: a piece's follow its parent's.</summary>
        internal (Vector2 Min, Vector2 Max)[] Boxes = new (Vector2, Vector2)[16];

        internal void Reserve(int count) {
            if (count > Boxes.Length)
                Array.Resize(ref Boxes, Math.Max(count, Boxes.Length * 2));
        }
    }

    [ThreadStatic] private static Scratch? t_scratch;

    internal static bool StrokeBezier(PixelSceneBuilder scene, ReadOnlySpan<Vector2> curve, IReadOnlyList<GeometryLabel> labels,
        float padding, int color, float width, int part, out Vector2 tip, out Vector2 back, StrokePattern? pattern = null, bool dotted = false) =>
        StrokeBezier(scene, curve, new LabelGrid(labels), padding, color, width, part, out tip, out back, pattern, dotted);

    internal static bool StrokeBezier(PixelSceneBuilder scene, ReadOnlySpan<Vector2> curve, LabelGrid labels,
        float padding, int color, float width, int part, out Vector2 tip, out Vector2 back, StrokePattern? pattern = null, bool dotted = false) {
        Vector2 low = curve.IsEmpty ? default : curve[0], high = low;
        foreach (Vector2 point in curve) {
            low = Vector2.Min(low, point);
            high = Vector2.Max(high, point);
        }
        Scratch scratch = t_scratch ?? new();
        t_scratch = null;
        List<Vector2> run = scratch.Run;
        run.Clear();
        try {
            // The labels the curve's hull meets, framed by the padding, found through the index rather than among every label. A hull
            // over much of the drawing would find most of them: each piece of that curve looks for its own, once it is short enough.
            int near = labels.Wide(low, high, padding) ? NotFound : labels.Near(low, high, padding, scratch, 0);
            Vector2 last = default, previous = default;
            bool drawn = false;
            for (int i = 0; i + 3 < curve.Length; i += 3)
                Split(curve[i], curve[i + 1], curve[i + 2], curve[i + 3], 0, 0, near);
            Flush();
            tip = last;
            Vector2 direction = previous - last;
            back = direction.LengthSquared() > 0 ? Vector2.Normalize(direction) : Vector2.Zero;
            return drawn && back != Vector2.Zero;

            // Each level of the split keeps the labels its piece's hull meets: a piece lies in its parent's hull, so it meets no
            // other. The boxes near the parent piece are the count from there on, or NotFound; this piece's follow them.
            void Split(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int depth, int from, int count) {
                var min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
                var max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
                int to = 0, meeting = 0;
                bool meets;
                if (count == NotFound && labels.Wide(min, max, padding)) {
                    if (labels.Covered(min, max, padding)) {
                        Flush();
                        return;
                    }
                    (meets, meeting) = (labels.Any(min, max, padding), NotFound);
                }
                else {
                    if (count == NotFound)
                        (from, count) = (0, labels.Near(min, max, padding, scratch, 0));
                    to = from + count;
                    scratch.Reserve(to + count);
                    (Vector2 Min, Vector2 Max)[] boxes = scratch.Boxes;
                    for (int k = from; k < from + count; k++) {
                        if (!Meets(boxes[k], min, max))
                            continue;
                        if (Covers(boxes[k], min, max)) {
                            Flush();
                            return;
                        }
                        boxes[to + meeting++] = boxes[k];
                    }
                    meets = meeting > 0;
                }
                if (!meets) {
                    if (run.Count == 0)
                        run.Add(a);
                    run.Add(b);
                    run.Add(c);
                    run.Add(d);
                    return;
                }
                if (depth == Levels - 1) {
                    Flush();
                    return;
                }
                Vector2 ab = (a + b) / 2, bc = (b + c) / 2, cd = (c + d) / 2;
                Vector2 abc = (ab + bc) / 2, bcd = (bc + cd) / 2, middle = (abc + bcd) / 2;
                Split(a, ab, abc, middle, depth + 1, to, meeting);
                Split(middle, bcd, cd, d, depth + 1, to, meeting);
            }

            void Flush() {
                if (run.Count == 0)
                    return;
                ReadOnlySpan<Vector2> segment = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(run);
                scene.StrokeBezier(segment, color, width, dotted || pattern is not null, pattern);
                if (part >= 0)
                    scene.Curve(part, segment);
                last = segment[^1];
                previous = last;
                for (int i = segment.Length - 2; i >= 0 && previous == last; i--)
                    previous = segment[i];
                drawn = true;
                run.Clear();
            }
        }
        finally {
            t_scratch = scratch;
        }
    }

    // A label's box framed by the padding, turned with the label.
    private static (Vector2 Min, Vector2 Max) Box(in GeometryLabel label, float padding) {
        float height = MathF.Max(label.LineHeight, label.FontSize);
        Vector2 min = new(label.Left - padding, label.Y - (height / 2) - padding);
        Vector2 max = new(label.Left + label.Width + padding, label.Y + (height / 2) + padding);
        if (label.Rotation != 0) {
            var rotation = new PointRotation(label.Rotation, new(label.X, label.Y));
            Vector2 a = rotation.Turn(min), b = rotation.Turn(new(max.X, min.Y));
            Vector2 c = rotation.Turn(max), d = rotation.Turn(new(min.X, max.Y));
            min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
        }
        return (min, max);
    }

    /// <summary>
    /// The labels a drawing's curves stop at, in a grid of their unframed boxes, so that each curve looks only at the cells its hull
    /// covers. Built once the labels are all placed; a label whose box is not finite is looked at by every curve.
    /// </summary>
    internal sealed class LabelGrid {
        private readonly IReadOnlyList<GeometryLabel> _labels;
        private readonly Vector2 _origin;
        private readonly float _cell;
        private readonly int _columns, _rows;
        // The labels of cell c are _items[_start[c].._start[c + 1]]; those beyond _start[^1] are in no cell and always looked at.
        private readonly int[] _start = [], _items = [];
        private readonly int[] _seen;
        private int _query;

        internal LabelGrid(IReadOnlyList<GeometryLabel> labels) {
            _labels = labels;
            int count = labels.Count;
            _seen = new int[count];
            if (count <= 8) {
                // Few labels: no grid, every curve looks at each.
                _items = new int[count];
                for (int i = 0; i < count; i++)
                    _items[i] = i;
                _start = [0];
                return;
            }
            var boxes = new (Vector2 Min, Vector2 Max)[count];
            Vector2 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
            for (int i = 0; i < count; i++) {
                boxes[i] = Box(labels[i], 0);
                if (Finite(boxes[i])) {
                    low = Vector2.Min(low, boxes[i].Min);
                    high = Vector2.Max(high, boxes[i].Max);
                }
            }
            var extent = Vector2.Max(high - low, Vector2.One);
            // Cells of about four labels each. A drawing far wider than it is high (or higher than wide) gets no more of them along it than
            // it has labels, and larger ones for that.
            int most = Math.Max(count, 64);
            bool finite = float.IsFinite(extent.X) && float.IsFinite(extent.Y);
            _cell = finite ? MathF.Max(MathF.Max(MathF.Sqrt(extent.X * extent.Y / count) * 2, MathF.Max(extent.X, extent.Y) / most), 1) : 1;
            _origin = float.IsFinite(low.X) ? low : Vector2.Zero;
            _columns = finite ? Math.Clamp((int)(extent.X / _cell) + 1, 1, most + 1) : 1;
            _rows = finite ? Math.Clamp((int)(extent.Y / _cell) + 1, 1, most + 1) : 1;
            int cells = _columns * _rows;
            _start = new int[cells + 2];
            bool[] within = finite ? Within(boxes, cells) : new bool[count];
            int outside = 0;
            for (int i = 0; i < count; i++) {
                if (!Finite(boxes[i])) {
                    outside++;
                    continue;
                }
                if (within[i])
                    continue;
                (int x0, int y0, int x1, int y1) = Cells(boxes[i].Min, boxes[i].Max);
                for (int y = y0; y <= y1; y++) {
                    for (int x = x0; x <= x1; x++)
                        _start[(y * _columns) + x + 1]++;
                }
            }
            for (int c = 1; c <= cells; c++)
                _start[c] += _start[c - 1];
            _items = new int[_start[cells] + outside];
            _start[cells + 1] = _start[cells];
            int[] fill = new int[cells];
            Array.Copy(_start, fill, cells);
            int beyond = _start[cells];
            for (int i = 0; i < count; i++) {
                if (!Finite(boxes[i])) {
                    _items[beyond++] = i;
                    continue;
                }
                if (within[i])
                    continue;
                (int x0, int y0, int x1, int y1) = Cells(boxes[i].Min, boxes[i].Max);
                for (int y = y0; y <= y1; y++) {
                    for (int x = x0; x <= x1; x++)
                        _items[fill[(y * _columns) + x]++] = i;
                }
            }
            _start = _start[..(cells + 1)];
        }

        /// <summary>
        /// The labels that lie within another: a curve that meets or is covered by one of them meets or is covered by the other too, so
        /// they change nothing. Thousands of labels in one place, as links between the same two boxes have, leave the few outermost.
        /// </summary>
        private bool[] Within((Vector2 Min, Vector2 Max)[] boxes, int cells) {
            int count = boxes.Length;
            bool[] within = new bool[count];
            // From the largest on, so that a label's outer one is there before it.
            int[] order = new int[count];
            float[] areas = new float[count];
            for (int i = 0; i < count; i++) {
                Vector2 size = boxes[i].Max - boxes[i].Min;
                order[i] = i;
                areas[i] = Finite(boxes[i]) ? -size.X * size.Y : float.PositiveInfinity;
            }
            Array.Sort(areas, order);
            // The labels kept so far in each cell, as chains through links (label, next) from 1.
            int[] first = new int[cells];
            var links = new List<(int Label, int Next)>(count + 1) { default };
            foreach (int i in order) {
                // The padding turns with a turned label, so its box does not grow as the others do.
                if (!Finite(boxes[i]) || _labels[i].Rotation != 0)
                    continue;
                (Vector2 min, Vector2 max) = boxes[i];
                (int x0, int y0, int x1, int y1) = Cells(min, max);
                for (int link = first[(y0 * _columns) + x0]; link != 0 && !within[i]; link = links[link].Next)
                    within[i] = Covers(boxes[links[link].Label], min, max);
                if (within[i])
                    continue;
                for (int y = y0; y <= y1; y++) {
                    for (int x = x0; x <= x1; x++) {
                        ref int head = ref first[(y * _columns) + x];
                        links.Add((i, head));
                        head = links.Count - 1;
                    }
                }
            }
            return within;
        }

        private static bool Finite((Vector2 Min, Vector2 Max) box) =>
            float.IsFinite(box.Min.X) && float.IsFinite(box.Min.Y) && float.IsFinite(box.Max.X) && float.IsFinite(box.Max.Y);

        private (int X0, int Y0, int X1, int Y1) Cells(Vector2 min, Vector2 max) =>
            (Cell(min.X - _origin.X, _columns), Cell(min.Y - _origin.Y, _rows), Cell(max.X - _origin.X, _columns), Cell(max.Y - _origin.Y, _rows));

        private int Cell(float offset, int cells) => offset <= 0 ? 0 : offset >= cells * _cell ? cells - 1 : Math.Min((int)(offset / _cell), cells - 1);

        // A turned label's framed box reaches at most the padding times the square root of two past its unframed one.
        private (int X0, int Y0, int X1, int Y1) Cells(Vector2 low, Vector2 high, float padding) {
            var reach = new Vector2((MathF.Abs(padding) * 1.5f) + 1);
            return Cells(low - reach, high + reach);
        }

        internal int Count => _labels.Count;

        /// <summary>The places labels have in the cells: what a curve through all of them looks at.</summary>
        internal int Placed => _items.Length;

        /// <summary>Whether a hull is over so many cells that finding every label in them is more than its pieces need.</summary>
        internal bool Wide(Vector2 low, Vector2 high, float padding) {
            if (_start.Length <= 1 || !Finite((low, high)))
                return false;
            (int x0, int y0, int x1, int y1) = Cells(low, high, padding);
            return (long)(x1 - x0 + 1) * (y1 - y0 + 1) > MostCells;
        }

        /// <summary>
        /// Writes the framed boxes of the labels that may meet <paramref name="low"/> to <paramref name="high"/>, each once, to the scratch's
        /// from <paramref name="at"/> on: a superset, which the caller tests exactly. Returns how many.
        /// </summary>
        internal int Near(Vector2 low, Vector2 high, float padding, Scratch scratch, int at) {
            int from = at, cells = _start.Length - 1;
            if (++_query == int.MaxValue) {
                Array.Clear(_seen);
                _query = 1;
            }
            if (cells > 0 && Finite((low, high))) {
                (int x0, int y0, int x1, int y1) = Cells(low, high, padding);
                for (int y = y0; y <= y1; y++)
                    Take(_items.AsSpan(_start[(y * _columns) + x0].._start[(y * _columns) + x1 + 1]));
            }
            else {
                // A hull that is not finite: every label in a cell.
                Take(_items.AsSpan(0, _start[cells]));
            }
            Take(_items.AsSpan(_start[cells]));
            return at - from;

            void Take(ReadOnlySpan<int> items) {
                scratch.Reserve(at + items.Length);
                foreach (int item in items) {
                    if (_seen[item] == _query)
                        continue;
                    _seen[item] = _query;
                    scratch.Boxes[at++] = Box(_labels[item], padding);
                }
            }
        }

        /// <summary>Whether any label's framed box meets the finite hull.</summary>
        internal bool Any(Vector2 low, Vector2 high, float padding) {
            (int x0, int y0, int x1, int y1) = Cells(low, high, padding);
            for (int y = y0; y <= y1; y++) {
                foreach (int item in _items.AsSpan(_start[(y * _columns) + x0].._start[(y * _columns) + x1 + 1])) {
                    if (Meets(Box(_labels[item], padding), low, high))
                        return true;
                }
            }

            foreach (int item in _items.AsSpan(_start[^1])) {
                if (Meets(Box(_labels[item], padding), low, high))
                    return true;
            }

            return false;
        }

        /// <summary>Whether one label's framed box covers the whole finite hull: it is in the cells about the hull's corner.</summary>
        internal bool Covered(Vector2 low, Vector2 high, float padding) {
            (int x0, int y0, int x1, int y1) = Cells(low, low, padding);
            for (int y = y0; y <= y1; y++) {
                foreach (int item in _items.AsSpan(_start[(y * _columns) + x0].._start[(y * _columns) + x1 + 1])) {
                    if (Covers(Box(_labels[item], padding), low, high))
                        return true;
                }
            }

            foreach (int item in _items.AsSpan(_start[^1])) {
                if (Covers(Box(_labels[item], padding), low, high))
                    return true;
            }

            return false;
        }
    }

    /// <summary>In place of a count: the labels near a piece have not been looked up yet.</summary>
    private const int NotFound = -1;

    /// <summary>The most cells of the index a piece looks its labels up in; one over more is split first.</summary>
    private const int MostCells = 16;

    /// <summary>How deep a piece of curve is split at a label's edge before the rest of it is left out.</summary>
    private const int Levels = 13;

    private static bool Meets((Vector2 Min, Vector2 Max) box, Vector2 min, Vector2 max) =>
        !(min.X > box.Max.X || max.X < box.Min.X || min.Y > box.Max.Y || max.Y < box.Min.Y);

    private static bool Covers((Vector2 Min, Vector2 Max) box, Vector2 min, Vector2 max) =>
        min.X >= box.Min.X && max.X <= box.Max.X && min.Y >= box.Min.Y && max.Y <= box.Max.Y;
}
