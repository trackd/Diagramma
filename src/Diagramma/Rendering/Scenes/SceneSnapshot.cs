using System.Numerics;

namespace Diagramma.Rendering;

/// <summary>Cells of a grid over an image, each on or off, and the rectangles that cover those that are on.</summary>
internal sealed class TileMap {
    // A rectangle costs about as much as this many cells of it (a palette of its own), so nearer ones are joined.
    private const int Cost = 24, MaxRectangles = 48;
    private bool[] _tiles = [];
    private readonly List<(int Left, int Top, int Right, int Bottom)> _rectangles = [];

    internal int Columns { get; private set; }
    internal int Rows { get; private set; }
    internal int TileWidth { get; private set; }
    internal int TileHeight { get; private set; }
    internal int Count { get; private set; }
    internal bool this[int column, int row] => _tiles[(row * Columns) + column];

    internal void Reset(int width, int height, int tileWidth, int tileHeight) {
        (TileWidth, TileHeight) = (tileWidth, tileHeight);
        (Columns, Rows) = ((width + tileWidth - 1) / tileWidth, (height + tileHeight - 1) / tileHeight);
        if (_tiles.Length < Columns * Rows)
            _tiles = new bool[Columns * Rows];
        _tiles.AsSpan(0, Columns * Rows).Clear();
        Count = 0;
    }

    internal void Fill() {
        _tiles.AsSpan(0, Columns * Rows).Fill(true);
        Count = Columns * Rows;
    }

    internal void Add(int column, int row) {
        ref bool tile = ref _tiles[(row * Columns) + column];
        Count += tile ? 0 : 1;
        tile = true;
    }

    /// <summary>The tiles a rectangle of pixels is in. One that is not finite is everywhere.</summary>
    internal void Add(Vector2 min, Vector2 max) {
        if (!float.IsFinite(min.X + min.Y + max.X + max.Y)) {
            Fill();
            return;
        }
        int left = (int)Math.Clamp(MathF.Floor(min.X / TileWidth), 0, Columns), right = (int)Math.Clamp(MathF.Floor(max.X / TileWidth), -1, Columns - 1);
        int top = (int)Math.Clamp(MathF.Floor(min.Y / TileHeight), 0, Rows), bottom = (int)Math.Clamp(MathF.Floor(max.Y / TileHeight), -1, Rows - 1);
        for (int row = top; row <= bottom; row++) {
            for (int column = left; column <= right; column++)
                Add(column, row);
        }
    }

    /// <summary>Rectangles of tiles that do not overlap and hold every tile that is on, with few others.</summary>
    internal List<(int Left, int Top, int Right, int Bottom)> Cover() {
        List<(int Left, int Top, int Right, int Bottom)> found = _rectangles;
        found.Clear();
        // Most of it is as quick to do whole.
        if (Count * 2 > Columns * Rows) {
            found.Add((0, 0, Columns, Rows));
            return found;
        }
        for (int row = 0; row < Rows; row++) {
            ReadOnlySpan<bool> line = _tiles.AsSpan(row * Columns, Columns);
            for (int left = line.IndexOf(true); left >= 0;) {
                int length = line[left..].IndexOf(false), right = length < 0 ? Columns : left + length;
                Join((left, row, right, row + 1));
                int next = line[right..].IndexOf(true);
                left = next < 0 ? -1 : right + next;
            }
        }
        return found;

        // Joining can make one that overlaps others, so it starts over with what it became.
        void Join((int Left, int Top, int Right, int Bottom) piece) {
            int i = 0;
            while (i < found.Count) {
                (int Left, int Top, int Right, int Bottom) other = found[i];
                (int Left, int Top, int Right, int Bottom) both = (Math.Min(piece.Left, other.Left), Math.Min(piece.Top, other.Top), Math.Max(piece.Right, other.Right), Math.Max(piece.Bottom, other.Bottom));
                bool overlap = piece.Left < other.Right && other.Left < piece.Right && piece.Top < other.Bottom && other.Top < piece.Bottom;
                if (!overlap && found.Count < MaxRectangles && Area(both) > Area(piece) + Area(other) + Cost) {
                    i++;
                    continue;
                }
                piece = both;
                found.RemoveAt(i);
                i = 0;
            }
            found.Add(piece);
        }

        static int Area((int Left, int Top, int Right, int Bottom) piece) {
            return (piece.Right - piece.Left) * (piece.Bottom - piece.Top);
        }
    }
}

public sealed partial class PixelScene {
    /// <summary>What a scene drew, to find where it differs from what is drawn next.</summary>
    internal sealed class Snapshot {
        private PixelCommand[] _commands = [], _marks = [];
        private Vector2[] _points = [], _markPoints = [];
        private GeometryLabel[] _labels = [];
        private int _count, _markCount, _marksAt;

        internal void Take(PixelScene scene) {
            Copy(scene._commands, scene._count, ref _commands);
            Copy(scene._marks, scene._markCount, ref _marks);
            Copy(scene._points, Points(scene._commands, scene._count), ref _points);
            Copy(scene._markPoints, Points(scene._marks, scene._markCount), ref _markPoints);
            int labels = scene._labelCount;
            if (_labels.Length > labels)
                Array.Clear(_labels, labels, _labels.Length - labels);
            Copy(scene._labels, labels, ref _labels);
            (_count, _markCount, _marksAt) = (scene._count, scene._markCount, scene._marksAt);
        }

        private static int Points(PixelCommand[] commands, int count) {
            int end = 0;
            for (int i = 0; i < count; i++) {
                if (commands[i].HasPoints)
                    end = Math.Max(end, commands[i].First + commands[i].Count);
            }
            return end;
        }

        private static void Copy<T>(T[] from, int count, ref T[] to) {
            if (to.Length < count)
                to = new T[Math.Max(count, to.Length + (to.Length / 2))];
            Array.Copy(from, to, count);
        }

        /// <summary>Turns on the tiles where the scene may look different now.</summary>
        internal void Compare(PixelScene scene, float scale, float line, TileMap tiles) {
            Compare(_commands, _points, _count, scene._commands, scene._points, scene._count, scene._labels, scale, line, tiles);
            Compare(_marks, _markPoints, _markCount, scene._marks, scene._markPoints, scene._markCount, scene._labels, scale, line, tiles);
            // Marks that are drawn earlier or later may be over something else.
            if (_marksAt != scene._marksAt) {
                for (int i = 0; i < scene._markCount; i++)
                    Bounds(scene._marks[i], scene._markPoints, scene._labels, scale, line, tiles);
            }
        }

        private void Compare(PixelCommand[] old, Vector2[] oldPoints, int oldCount, PixelCommand[] now, Vector2[] points, int count, GeometryLabel[] labels, float scale, float line, TileMap tiles) {
            int start = 0, tail = 0;
            if (oldCount != count) {
                // Something was added or taken away: what is before it and after it is still in its place.
                int both = Math.Min(oldCount, count);
                while (start < both && Same(start, start))
                    start++;
                while (tail < both - start && Same(oldCount - 1 - tail, count - 1 - tail))
                    tail++;
                for (int i = start; i < oldCount - tail; i++)
                    Bounds(old[i], oldPoints, _labels, scale, line, tiles);
                for (int i = start; i < count - tail; i++)
                    Bounds(now[i], points, labels, scale, line, tiles);
                return;
            }
            for (; start < count; start++) {
                if (Same(start, start))
                    continue;
                // Dashes after a point that moved move too.
                if (now[start].HasPoints && now[start].Count > 2 && !now[start].Dotted && now[start].Kind is not PixelCommandKind.FillRing && old[start].WithoutFirst() == now[start].WithoutFirst()) {
                    Moved(now[start], oldPoints.AsSpan(old[start].First, old[start].Count), points.AsSpan(now[start].First, now[start].Count), scale, line, tiles);
                    continue;
                }
                Bounds(old[start], oldPoints, _labels, scale, line, tiles);
                Bounds(now[start], points, labels, scale, line, tiles);
            }

            bool Same(int a, int b) {
                ref readonly PixelCommand x = ref old[a];
                ref readonly PixelCommand y = ref now[b];
                if (x.WithoutFirst() != y.WithoutFirst())
                    return false;
                return x.Kind switch {
                    PixelCommandKind.Label => _labels[x.First] == labels[y.First],
                    // Its shape is in First.
                    PixelCommandKind.FillShadowShape => x.First == y.First,
                    _ => !x.HasPoints || oldPoints.AsSpan(x.First, x.Count).SequenceEqual(points.AsSpan(y.First, y.Count)),
                };
            }
        }

        /// <summary>
        /// An outline or line with points in other places: only what is between the points around those that moved, before and
        /// now, looks different, and the inside of an outline no farther than that.
        /// </summary>
        private static void Moved(in PixelCommand command, ReadOnlySpan<Vector2> old, ReadOnlySpan<Vector2> now, float scale, float line, TileMap tiles) {
            // A Bézier's control points move all of their piece.
            int near = command.Kind == PixelCommandKind.StrokeBezier ? 3 : 1, count = now.Length;
            bool closed = command.Kind is PixelCommandKind.FillPolygon or PixelCommandKind.FillGradientPolygon or PixelCommandKind.StrokePolygon;
            Vector2 edge = new(MathF.Max(command.Width * line, 0.5f) + 2);
            for (int i = 0; i < count; i++) {
                if (old[i] == now[i])
                    continue;
                int end = i + 1;
                while (end < count && old[end] != now[end])
                    end++;
                Vector2 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
                for (int at = i - near; at < end + near; at++) {
                    if (!closed && (at < 0 || at >= count))
                        continue;
                    int point = (at + count) % count;
                    (min, max) = (Vector2.Min(min, Vector2.Min(old[point], now[point])), Vector2.Max(max, Vector2.Max(old[point], now[point])));
                }
                tiles.Add((min * scale) - edge, (max * scale) + edge);
                i = end;
            }
        }

        private static void Bounds(in PixelCommand command, Vector2[] points, GeometryLabel[] labels, float scale, float line, TileMap tiles) {
            if (command.Kind == PixelCommandKind.Label) {
                GeometryLabel label = labels[command.First];
                label = label with {
                    X = label.X * scale,
                    Y = label.Y * scale,
                    Width = label.Width * scale,
                    FontSize = label.FontSize * scale,
                    LineHeight = label.LineHeight * scale,
                };
                (Vector2 low, Vector2 high) = label.InkBounds();
                tiles.Add(low - new Vector2(2.5f), high + new Vector2(2.5f));
                return;
            }
            if (!Extent(command, points, out Vector2 min, out Vector2 max))
                return;
            Vector2 edge = new(MathF.Max(command.Width * line, 0.5f) + 2);
            tiles.Add((min * scale) - edge, (max * scale) + edge);
        }
    }

    /// <summary>What a shape's points or box reach over, at scale 1 and without its stroke's width; false for a command that has none.</summary>
    internal static bool Extent(in PixelCommand command, ReadOnlySpan<Vector2> points, out Vector2 min, out Vector2 max) {
        (min, max) = (default, default);
        switch (command.Kind) {
            case PixelCommandKind.FillEllipse or PixelCommandKind.StrokeEllipse or PixelCommandKind.FillSector or PixelCommandKind.StrokeArc:
                (min, max) = (command.A - command.B, command.A + command.B);
                return true;
            case PixelCommandKind.FillRectangle or PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokeLine or PixelCommandKind.GroupStart:
                (min, max) = (Vector2.Min(command.A, command.B), Vector2.Max(command.A, command.B));
                return true;
            case PixelCommandKind.FillShadowShape:
                return ShadowExtent(command, out min, out max);
            case PixelCommandKind.FillRing:
                return RingExtent(command, points, out min, out max);
            case PixelCommandKind.Label or PixelCommandKind.GroupEnd:
                return false;
            default:
                return command.Count != 0 && Around(points.Slice(command.First, command.Count), out min, out max);
        }
    }

    // Apart from Extent, whose every call would clear their buffers of points.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool ShadowExtent(in PixelCommand command, out Vector2 min, out Vector2 max) {
        PointBuffer buffer = default;
        Span<Vector2> outline = buffer;
        return Around(outline[..ShadowOutline(command, outline)], out min, out max);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool RingExtent(in PixelCommand command, ReadOnlySpan<Vector2> points, out Vector2 min, out Vector2 max) {
        (double from, double to) = RingOutline.Kept(points.Slice(command.First, RingOutline.TurnPoints));
        int count = RingOutline.PointCount(command.B.Y, from, to);
        Vector2[]? lent = count > StackPoints ? ArrayPool<Vector2>.Shared.Rent(count) : null;
        PointBuffer buffer = default;
        Span<Vector2> ring = lent is null ? ((Span<Vector2>)buffer)[..count] : lent.AsSpan(0, count);
        RingOutline.Fill(command.A, command.B.X, command.B.Y, from, to, ring);
        bool any = Around(ring, out min, out max);
        if (lent is not null)
            ArrayPool<Vector2>.Shared.Return(lent);
        return any;
    }

    private static bool Around(ReadOnlySpan<Vector2> points, out Vector2 min, out Vector2 max) {
        (min, max) = points.IsEmpty ? default : (points[0], points[0]);
        foreach (Vector2 point in points)
            (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
        return !points.IsEmpty;
    }

    /// <summary>
    /// Draws again what is in some rectangles of tiles, over an image of the same size and options. Inside them the pixels are
    /// what drawing everything would have made them.
    /// </summary>
    internal void Repaint(in RasterSettings host, RgbaRaster target, TileMap tiles) {
        RasterSettings options = Themed(host);
        ThrowIfPaintsTooMuch(options, target.Width, target.Height);
        Span<Vector2> scratch = stackalloc Vector2[512];
        foreach ((int left, int top, int right, int bottom) in tiles.Cover()) {
            (int x, int y) = (left * tiles.TileWidth, top * tiles.TileHeight);
            (int x2, int y2) = (Math.Min(right * tiles.TileWidth, target.Width), Math.Min(bottom * tiles.TileHeight, target.Height));
            var painter = new PixelPainter(target.PixelSpan, target.Width, target.Height, target.Coverage);
            painter.Clip(x, y, x2, y2);
            painter.Clear(x, y, x2, y2, options.Background < 0 ? 0 : RgbaRaster.Pack(options.Background));
            var sink = new PixelSink(painter, scratch, true, options.Background);
            Draw(options, ref sink);
        }
    }
}
