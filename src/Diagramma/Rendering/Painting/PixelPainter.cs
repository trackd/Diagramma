using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Diagramma.Rendering.Painting;

/// <summary>
/// Coverage-based anti-aliased drawing into straight-alpha RGBA bytes. Pixel <c>i</c> covers
/// <c>[i, i + 1)</c>. Polygons use four sub-scanlines with exact horizontal span coverage; strokes use
/// the distance to a capsule. Nothing here allocates.
/// </summary>
internal ref struct PixelPainter {
    internal const int MaxCrossings = 256;
    private readonly Span<byte> _pixels;
    private readonly Span<float> _coverage;
    private readonly int _width;
    private readonly int _height;
    private byte _r, _g, _b;
    private float _opacity;
    // A stroke's gradient from left to right; none where the reciprocal of its length is 0.
    private float _gradientLeft, _gradientReciprocal;
    private RgbaColor _gradientFrom, _gradientTo;
    private int _clipLeft, _clipTop, _clipRight, _clipBottom;

    internal PixelPainter(Span<byte> pixels, int width, int height, Span<float> coverage) {
        _pixels = pixels;
        _width = width;
        _height = height;
        _coverage = coverage;
        _opacity = 1;
        (_clipRight, _clipBottom) = (width, height);
    }

    /// <summary>Draws only inside a rectangle from now on, with the pixels it would have drawn there anyway.</summary>
    internal void Clip(int left, int top, int right, int bottom) =>
        (_clipLeft, _clipTop, _clipRight, _clipBottom) = (Math.Max(0, left), Math.Max(0, top), Math.Min(_width, right), Math.Min(_height, bottom));

    private int _coveredLeft, _coveredTop, _coveredRight, _coveredBottom;

    /// <summary>
    /// Names whole pixels that an opaque fill is about to paint over: until this is called again, translucent runs leave them as
    /// they are. The picture is the same, and a shadow under a large box costs its rim.
    /// </summary>
    internal void Cover(int left, int top, int right, int bottom) => (_coveredLeft, _coveredTop, _coveredRight, _coveredBottom) = (left, top, right, bottom);

    /// <summary>Whether something in these bounds, and a pixel around them, is outside of the clip.</summary>
    internal readonly bool Misses(float left, float top, float right, float bottom) =>
        right + 1 < _clipLeft || left - 1 > _clipRight || bottom + 1 < _clipTop || top - 1 > _clipBottom;

    /// <summary>The whole pixels between two corners that may be drawn on; false where there are none.</summary>
    internal readonly bool Inside(Vector2 min, Vector2 max, out int left, out int top, out int right, out int bottom) {
        left = (int)Math.Clamp(MathF.Floor(min.X), _clipLeft, _clipRight);
        top = (int)Math.Clamp(MathF.Floor(min.Y), _clipTop, _clipBottom);
        right = (int)Math.Clamp(MathF.Ceiling(max.X), _clipLeft, _clipRight);
        bottom = (int)Math.Clamp(MathF.Ceiling(max.Y), _clipTop, _clipBottom);
        return left < right && top < bottom;
    }

    /// <summary>Copies a rectangle of pixels.</summary>
    internal readonly void Keep(int left, int top, int right, int bottom, Span<byte> under) {
        int row = 4 * (right - left);
        for (int y = top; y < bottom; y++)
            _pixels.Slice(((y * _width) + left) * 4, row).CopyTo(under[((y - top) * row)..]);
    }

    /// <summary>
    /// Leaves <paramref name="share"/> of what was drawn on a rectangle since <paramref name="under"/> was copied from it. What was drawn
    /// is over what was there, so the share of the difference is what a layer of its own, faded, would have given.
    /// </summary>
    internal readonly void Fade(int left, int top, int right, int bottom, ReadOnlySpan<byte> under, byte share) {
        int row = 4 * (right - left), rest = 255 - share;
        for (int y = top; y < bottom; y++) {
            Span<uint> now = MemoryMarshal.Cast<byte, uint>(_pixels.Slice(((y * _width) + left) * 4, row));
            ReadOnlySpan<uint> before = MemoryMarshal.Cast<byte, uint>(under.Slice((y - top) * row, row));
            for (int x = 0; x < now.Length; x++) {
                if (now[x] == before[x])
                    continue;
                Span<byte> drawn = MemoryMarshal.AsBytes(now.Slice(x, 1));
                ReadOnlySpan<byte> old = MemoryMarshal.AsBytes(before.Slice(x, 1));
                int mine = drawn[3] * share, its = old[3] * rest, total = mine + its;
                if (total == 0) {
                    now[x] = 0;
                    continue;
                }
                for (int i = 0; i < 3; i++)
                    drawn[i] = (byte)(((drawn[i] * mine) + (old[i] * its) + (total / 2)) / total);
                drawn[3] = (byte)((total + 127) / 255);
            }
        }
    }

    internal readonly int Width => _width;
    internal readonly int Height => _height;

    /// <summary>Resamples borrowed RGBA in premultiplied space, with fractional edge coverage and the current clip.</summary>
    internal void Image(in GeometryImage image, Vector2 min, Vector2 max) {
        if (!image.Available || max.X <= min.X || max.Y <= min.Y)
            return;
        int left = Math.Max(_clipLeft, (int)MathF.Floor(min.X)), right = Math.Min(_clipRight, (int)MathF.Ceiling(max.X));
        int top = Math.Max(_clipTop, (int)MathF.Floor(min.Y)), bottom = Math.Min(_clipBottom, (int)MathF.Ceiling(max.Y));
        ReadOnlySpan<byte> pixels = image.Pixels.Span;
        float sx = image.Width / (max.X - min.X), sy = image.Height / (max.Y - min.Y);
        for (int y = top; y < bottom; y++) {
            float sourceY = (y + 0.5f - min.Y) * sy - 0.5f, floorY = MathF.Floor(sourceY), fy = sourceY - floorY;
            int y0 = Math.Clamp((int)floorY, 0, image.Height - 1), y1 = Math.Clamp((int)floorY + 1, 0, image.Height - 1);
            float coverY = MathF.Min(y + 1, max.Y) - MathF.Max(y, min.Y);
            for (int x = left; x < right; x++) {
                float sourceX = (x + 0.5f - min.X) * sx - 0.5f, floorX = MathF.Floor(sourceX), fx = sourceX - floorX;
                int x0 = Math.Clamp((int)floorX, 0, image.Width - 1), x1 = Math.Clamp((int)floorX + 1, 0, image.Width - 1);
                Vector4 sample = Premultiplied(pixels, (y0 * image.Width + x0) * 4) * ((1 - fx) * (1 - fy))
                    + Premultiplied(pixels, (y0 * image.Width + x1) * 4) * (fx * (1 - fy))
                    + Premultiplied(pixels, (y1 * image.Width + x0) * 4) * ((1 - fx) * fy)
                    + Premultiplied(pixels, (y1 * image.Width + x1) * 4) * (fx * fy);
                if (sample.W <= 0)
                    continue;
                _r = (byte)Math.Clamp((int)(sample.X / sample.W + 0.5f), 0, 255);
                _g = (byte)Math.Clamp((int)(sample.Y / sample.W + 0.5f), 0, 255);
                _b = (byte)Math.Clamp((int)(sample.Z / sample.W + 0.5f), 0, 255);
                _opacity = Math.Clamp(sample.W / 255, 0, 1);
                Blend(x, y, coverY * (MathF.Min(x + 1, max.X) - MathF.Max(x, min.X)));
            }
        }

        static Vector4 Premultiplied(ReadOnlySpan<byte> pixels, int at) {
            float alpha = pixels[at + 3];
            return new(pixels[at] * alpha, pixels[at + 1] * alpha, pixels[at + 2] * alpha, alpha);
        }
    }

    internal void SetInk(int rgb) {
        // Each takes its own eight bits.
        _r = unchecked((byte)(rgb >> 16));
        _g = unchecked((byte)(rgb >> 8));
        _b = unchecked((byte)rgb);
        _opacity = 1;
    }

    /// <summary>Sets the ink; a translucent ink scales every coverage by its alpha.</summary>
    internal void SetInk(RgbaColor ink) {
        SetInk(ink.Rgb);
        _opacity = ink.Alpha / 255f;
    }

    /// <summary>Colors the strokes drawn until <see cref="ClearGradient"/> by where they are across the gradient, whatever the ink.</summary>
    internal void SetGradient(in GeometryGradient gradient) {
        _gradientLeft = gradient.Start.X;
        _gradientReciprocal = 1 / (gradient.End.X - gradient.Start.X);
        (_gradientFrom, _gradientTo) = (gradient.From, gradient.To);
    }

    internal void ClearGradient() => _gradientReciprocal = 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal readonly void Blend(int x, int y, float coverage) {
        coverage *= _opacity;
        if (x < _clipLeft || x >= _clipRight || y < _clipTop || y >= _clipBottom || coverage <= 0.002f)
            return;
        int offset = ((y * _width) + x) * 4;
        Span<byte> pixel = _pixels.Slice(offset, 4);
        if (coverage >= 0.998f) {
            pixel[0] = _r;
            pixel[1] = _g;
            pixel[2] = _b;
            pixel[3] = 255;
            return;
        }
        int alpha = (int)((coverage * 255) + 0.5f);
        int below = pixel[3];
        if (below == 0) {
            pixel[0] = _r;
            pixel[1] = _g;
            pixel[2] = _b;
            pixel[3] = (byte)alpha;
            return;
        }
        int rest = 255 - alpha;
        if (below == 255) {
            pixel[0] = (byte)(((_r * alpha) + (pixel[0] * rest) + 127) / 255);
            pixel[1] = (byte)(((_g * alpha) + (pixel[1] * rest) + 127) / 255);
            pixel[2] = (byte)(((_b * alpha) + (pixel[2] * rest) + 127) / 255);
            return;
        }
        // Straight-alpha "over": weights are source alpha and the destination's remaining share.
        int weight = below * rest / 255;
        int total = alpha + weight;
        pixel[0] = (byte)(((_r * alpha) + (pixel[0] * weight) + (total / 2)) / total);
        pixel[1] = (byte)(((_g * alpha) + (pixel[1] * weight) + (total / 2)) / total);
        pixel[2] = (byte)(((_b * alpha) + (pixel[2] * weight) + (total / 2)) / total);
        pixel[3] = (byte)total;
    }

    private readonly void BlendMultiply(int x, int y, float coverage) {
        float sourceAlpha = Math.Clamp(coverage * _opacity, 0, 1);
        if (x < _clipLeft || x >= _clipRight || y < _clipTop || y >= _clipBottom || sourceAlpha <= 0.002f)
            return;
        Span<byte> pixel = _pixels.Slice(((y * _width) + x) * 4, 4);
        float backdropAlpha = pixel[3] / 255f;
        float alpha = sourceAlpha + backdropAlpha * (1 - sourceAlpha);
        pixel[0] = Channel(_r, pixel[0]);
        pixel[1] = Channel(_g, pixel[1]);
        pixel[2] = Channel(_b, pixel[2]);
        pixel[3] = (byte)MathF.Round(alpha * 255);

        byte Channel(byte source, byte backdrop) => (byte)Math.Clamp(MathF.Round(
            (sourceAlpha * ((1 - backdropAlpha) * source + backdropAlpha * source * backdrop / 255f)
                + (1 - sourceAlpha) * backdropAlpha * backdrop) / alpha), 0, 255);
    }

    /// <summary>Blends wholly covered pixels of a row, which must be in the clip. What is the same below is the same afterwards.</summary>
    private readonly void BlendRun(int left, int right, int y) {
        Span<uint> row = MemoryMarshal.Cast<byte, uint>(_pixels).Slice(y * _width, right);
        if (_opacity == 1) {
            row[left..].Fill(RgbaRaster.Pack((_r << 16) | (_g << 8) | _b));
            return;
        }
        if (y >= _coveredTop && y < _coveredBottom && left < _coveredRight && right > _coveredLeft) {
            if (left < _coveredLeft)
                BlendRun(left, _coveredLeft, y);
            if (right > _coveredRight)
                BlendRun(_coveredRight, right, y);
            return;
        }
        for (int x = left; x < right;) {
            uint below = row[x];
            int run = x + 1 < right && row[x + 1] == below ? row[x..].IndexOfAnyExcept(below) : 1;
            if (run < 0)
                run = right - x;
            Blend(x, y, 1);
            row.Slice(x, run).Fill(row[x]);
            x += run;
        }
    }

    /// <summary>Sets whole pixels to a packed RGBA value (memory order), without blending.</summary>
    internal readonly void Clear(int left, int top, int right, int bottom, uint value) {
        left = Math.Clamp(left, _clipLeft, _clipRight);
        right = Math.Clamp(right, left, _clipRight);
        top = Math.Clamp(top, _clipTop, _clipBottom);
        bottom = Math.Clamp(bottom, top, _clipBottom);
        Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(_pixels);
        for (int y = top; y < bottom; y++)
            pixels.Slice((y * _width) + left, right - left).Fill(value);
    }

    /// <summary>Fills an axis-aligned rectangle with exact area coverage at its fractional edges.</summary>
    internal readonly void FillRectangle(float left, float top, float right, float bottom) {
        if (right <= left || bottom <= top)
            return;
        int x0 = Math.Max(_clipLeft, (int)MathF.Floor(left));
        int x1 = Math.Min(_clipRight, (int)MathF.Ceiling(right));
        int y0 = Math.Max(_clipTop, (int)MathF.Floor(top));
        int y1 = Math.Min(_clipBottom, (int)MathF.Ceiling(bottom));
        for (int y = y0; y < y1; y++) {
            float rowCoverage = MathF.Min(y + 1, bottom) - MathF.Max(y, top);
            for (int x = x0; x < x1; x++) {
                if (x >= left && x + 1 <= right && rowCoverage == 1) {
                    int end = Math.Max(x + 1, Math.Min(x1, (int)MathF.Min(right, int.MaxValue / 2)));
                    BlendRun(x, end, y);
                    x = end - 1;
                    continue;
                }
                float columnCoverage = MathF.Min(x + 1, right) - MathF.Max(x, left);
                Blend(x, y, rowCoverage * columnCoverage);
            }
        }
    }

    /// <summary>Fills a closed polygon (even-odd rule) with four sub-scanlines per pixel row.</summary>
    internal readonly void FillPolygon(ReadOnlySpan<Vector2> points, GeometryGradient? gradient = null, bool multiply = false) {
        if (points.Length < 3)
            return;
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity, minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
        foreach (Vector2 point in points) {
            minX = MathF.Min(minX, point.X);
            maxX = MathF.Max(maxX, point.X);
            minY = MathF.Min(minY, point.Y);
            maxY = MathF.Max(maxY, point.Y);
        }
        if (!float.IsFinite(minX + maxX + minY + maxY))
            return;
        int x0 = Math.Max(_clipLeft, (int)MathF.Floor(minX));
        int x1 = Math.Min(_clipRight - 1, (int)MathF.Ceiling(maxX));
        int y0 = Math.Max(_clipTop, (int)MathF.Floor(minY));
        int y1 = Math.Min(_clipBottom - 1, (int)MathF.Ceiling(maxY));
        if (x1 < x0 || y1 < y0)
            return;
        Span<Vector2> parts = stackalloc Vector2[MaxParts];
        int size = Parts(points, true, parts);
        // A row crosses each edge once at most.
        int most = Math.Max(points.Length, MaxCrossings), columns = x1 - x0 + 1;
        // A gradient that runs level has one ink per column, whatever the row: they are worked out once.
        bool level = gradient is { } across && across.Start.Y == across.End.Y;
        float[]? rented = points.Length > MaxCrossings || level ? System.Buffers.ArrayPool<float>.Shared.Rent(most + (level ? 4 * columns : 0)) : null;
        Span<float> crossings = rented is null ? stackalloc float[MaxCrossings] : rented.AsSpan(0, most);
        Span<float> inks = level ? rented.AsSpan(most, 4 * columns) : default;
        // The segments in a row, looked up once for its samples.
        int[]? rentedRow = points.Length > MaxCrossings ? System.Buffers.ArrayPool<int>.Shared.Rent(points.Length) : null;
        Span<int> inRow = rentedRow ?? stackalloc int[MaxCrossings];
        // Clear between rows: each row clears again what it wrote, so a slanting band pays for its breadth and not for its reach.
        Span<float> coverage = _coverage;
        coverage.Slice(x0, x1 - x0 + 2).Clear();
        PixelPainter painter = this;
        Vector2 direction = gradient is { } initial ? initial.End - initial.Start : default;
        float lengthSquared = direction.LengthSquared();
        if (level) {
            GeometryGradient fill = gradient!.Value;
            for (int column = 0; column < columns; column++) {
                RgbaColor ink = Ink(fill, x0 + column, y0);
                inks[column] = (ink.Rgb >> 16) & 255;
                inks[column + columns] = (ink.Rgb >> 8) & 255;
                inks[column + (2 * columns)] = ink.Rgb & 255;
                inks[column + (3 * columns)] = ink.Alpha / 255f;
            }
        }
        long work = 0;
        int inside = 0;
        float next = float.NegativeInfinity;
        for (int y = y0; y <= y1; y++) {
            // Up to the next point down the outline, a row has the segments of the row above it.
            if (y + 1 >= next)
                inside = InRow(points, y, inRow, parts, size, ref work, out next);
            ReadOnlySpan<int> row = inRow[..inside];
            if (row.IsEmpty || (gradient is null && !multiply && painter.SolidRow(points, row, y, x0, x1, crossings)))
                continue;
            int first = int.MaxValue, last = -1;
            for (int sample = 0; sample < 4; sample++) {
                float sy = y + ((sample + 0.5f) * 0.25f);
                int count = Crossings(points, row, sy, crossings);
                for (int i = 0; i + 1 < count; i += 2) {
                    float a = Math.Clamp(crossings[i], x0, x1 + 1);
                    float b = Math.Clamp(crossings[i + 1], x0, x1 + 1);
                    if (b <= a)
                        continue;
                    int ia = (int)a;
                    int ib = (int)b;
                    (first, last) = (Math.Min(first, ia), Math.Max(last, ib));
                    if (ia == ib) {
                        coverage[ia] += (b - a) * 0.25f;
                        continue;
                    }
                    coverage[ia] += (ia + 1 - a) * 0.25f;
                    AddQuarter(coverage[(ia + 1)..ib]);
                    coverage[ib] += (b - ib) * 0.25f;
                }
            }
            if (last < 0)
                continue;
            if (level)
                Ahead(first, y + 6);
            int begin = level && multiply ? MultiplyRow(coverage, inks, columns, x0, first, Math.Min(x1, last), y) : first;
            for (int x = begin, stop = Math.Min(x1, last); x <= stop; x++) {
                if (gradient is { } fill) {
                    if (coverage[x] <= 0)
                        continue;
                    if (level) {
                        int column = x - x0;
                        (painter._r, painter._g, painter._b) = ((byte)inks[column], (byte)inks[column + columns], (byte)inks[column + (2 * columns)]);
                        painter._opacity = inks[column + (3 * columns)];
                    }
                    else
                        painter.SetInk(Ink(fill, x, y));
                    if (multiply)
                        painter.BlendMultiply(x, y, MathF.Min(1, coverage[x]));
                    else
                        painter.Blend(x, y, MathF.Min(1, coverage[x]));
                    continue;
                }
                if (multiply) {
                    BlendMultiply(x, y, MathF.Min(1, coverage[x]));
                    continue;
                }
                if (coverage[x] == 1f) {
                    int run = coverage[x..(x1 + 1)].IndexOfAnyExcept(1f);
                    if (run < 0)
                        run = x1 + 1 - x;
                    BlendRun(x, x + run, y);
                    x += run - 1;
                    continue;
                }
                Blend(x, y, MathF.Min(1, coverage[x]));
            }
            coverage[first..(last + 1)].Clear();
            work += last + 1 - first;
        }
        t_fillWork += work;
        if (rented is not null)
            System.Buffers.ArrayPool<float>.Shared.Return(rented);
        if (rentedRow is not null)
            System.Buffers.ArrayPool<int>.Shared.Return(rentedRow);

        RgbaColor Ink(in GeometryGradient fill, int x, int y) {
            float t = lengthSquared > 0 ? Math.Clamp(Vector2.Dot(new Vector2(x + 0.5f, y + 0.5f) - fill.Start, direction) / lengthSquared, 0, 1) : 1;
            int from = fill.From.Rgb, to = fill.To.Rgb;
            int r = (int)MathF.Round(((from >> 16) & 255) * (1 - t) + ((to >> 16) & 255) * t);
            int g = (int)MathF.Round(((from >> 8) & 255) * (1 - t) + ((to >> 8) & 255) * t);
            int b = (int)MathF.Round((from & 255) * (1 - t) + (to & 255) * t);
            return new((r << 16) | (g << 8) | b, (byte)MathF.Round(fill.From.Alpha * (1 - t) + fill.To.Alpha * t));
        }
    }

    /// <summary>
    /// Asks for the pixels of a row further down before a fill comes to them: a slanting band has few in each row, and in a large
    /// picture every row is far enough in memory from the last that the fill would wait for it.
    /// </summary>
    private readonly unsafe void Ahead(int x, int y) {
        if (!Sse.IsSupported || y >= _height)
            return;
        ref byte pixel = ref _pixels[((y * _width) + x) * 4];
        Sse.Prefetch0(Unsafe.AsPointer(ref pixel));
    }

    /// <summary>
    /// What <see cref="BlendMultiply"/> does with the inks of the columns, four pixels at a time and with the same operations in the
    /// same order, so that the picture is the same; the pixel it stopped at, past the last or with less than four columns left.
    /// </summary>
    private readonly int MultiplyRow(ReadOnlySpan<float> coverage, ReadOnlySpan<float> inks, int columns, int x0, int first, int last, int y) {
        if (!Vector128.IsHardwareAccelerated || !BitConverter.IsLittleEndian || y < _clipTop || y >= _clipBottom)
            return first;
        Span<uint> row = MemoryMarshal.Cast<byte, uint>(_pixels).Slice(y * _width, _width);
        ReadOnlySpan<float> red = inks[..columns], green = inks.Slice(columns, columns), blue = inks.Slice(2 * columns, columns), opacity = inks.Slice(3 * columns, columns);
        Vector128<float> one = Vector128<float>.One, full = Vector128.Create(255f), least = Vector128.Create(0.002f);
        Vector128<uint> low = Vector128.Create(255u), solid = Vector128.Create(0xff000000u);
        int x = first;
        // Past the last pixel the coverage is empty and draws nothing, so the last four may reach over it.
        for (; x <= last && x - x0 + 4 <= columns; x += 4) {
            int column = x - x0;
            Vector128<float> source = Vector128.MinNative(one, Vector128.Create(coverage[x..])) * Vector128.Create(opacity[column..]);
            Vector128<float> drawn = Vector128.GreaterThan(source, least);
            if (drawn == Vector128<float>.Zero)
                continue;
            Vector128<uint> under = Vector128.Create<uint>(row[x..]), blended;
            Vector128<float> rest = one - source, r = Vector128.Create(red[column..]), g = Vector128.Create(green[column..]), b = Vector128.Create(blue[column..]);
            Vector128<float> underR = Vector128.ConvertToSingle((under & low).AsInt32()), underG = Vector128.ConvertToSingle(((under >>> 8) & low).AsInt32());
            Vector128<float> underB = Vector128.ConvertToSingle(((under >>> 16) & low).AsInt32());
            if ((under & solid) == solid) {
                // On opaque pixels the backdrop's alpha and the sum are exactly 1, and what they multiply and divide stays as it is.
                blended = Whole((source * (r * underR / full)) + (rest * underR), full)
                    | (Whole((source * (g * underG / full)) + (rest * underG), full) << 8)
                    | (Whole((source * (b * underB / full)) + (rest * underB), full) << 16) | solid;
            }
            else {
                Vector128<float> backdrop = Vector128.ConvertToSingle((under >>> 24).AsInt32()) / full, bare = one - backdrop, kept = rest * backdrop;
                Vector128<float> alpha = source + (backdrop * rest);
                blended = Whole(((source * ((bare * r) + (backdrop * r * underR / full))) + (kept * underR)) / alpha, full)
                    | (Whole(((source * ((bare * g) + (backdrop * g * underG / full))) + (kept * underG)) / alpha, full) << 8)
                    | (Whole(((source * ((bare * b) + (backdrop * b * underB / full))) + (kept * underB)) / alpha, full) << 16)
                    | (Whole(alpha * full, full) << 24);
            }
            Vector128.ConditionalSelect(drawn.AsUInt32(), blended, under).CopyTo(row[x..]);
        }
        return x;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Vector128<uint> Whole(Vector128<float> value, Vector128<float> full) =>
            Vector128.ConvertToInt32Native(Vector128.MinNative(Vector128.MaxNative(Vector128.Round(value), Vector128<float>.Zero), full)).AsUInt32();
    }

    /// <summary>
    /// Fills closed outlines given as directed edges (x1, y1, x2, y2) with exact area coverage. Opposite windings cut
    /// holes; overlapping outlines of the same winding add up to full coverage.
    /// </summary>
    internal readonly void FillEdges(ReadOnlySpan<Vector4> edges) {
        if (edges.IsEmpty)
            return;
        Vector4 low = new(float.PositiveInfinity), high = new(float.NegativeInfinity);
        foreach (Vector4 edge in edges) {
            low = Vector4.Min(low, edge);
            high = Vector4.Max(high, edge);
        }
        float minX = MathF.Min(low.X, low.Z), maxX = MathF.Max(high.X, high.Z), minY = MathF.Min(low.Y, low.W), maxY = MathF.Max(high.Y, high.W);
        if (!float.IsFinite(minX + maxX + minY + maxY) || maxX <= 0 || minX >= _width || Misses(minX, minY, maxX, maxY))
            return;
        int x0 = Math.Max(0, (int)MathF.Floor(minX));
        int x1 = Math.Min(_width, (int)MathF.Ceiling(maxX));
        int y0 = Math.Max(_clipTop, (int)MathF.Floor(minY));
        int y1 = Math.Min(_clipBottom, (int)MathF.Ceiling(maxY));
        if (x1 <= x0)
            return;
        Span<float> row = _coverage.Slice(x0, x1 - x0 + 2);
        for (int y = y0; y < y1; y++) {
            row.Clear();
            foreach (Vector4 edge in edges) {
                float direction = 1, ax = edge.X, ay = edge.Y, bx = edge.Z, by = edge.W;
                if (ay > by)
                    (direction, ax, ay, bx, by) = (-1, bx, by, ax, ay);
                float from = MathF.Max(ay, y), to = MathF.Min(by, y + 1);
                if (to <= from)
                    continue;
                float slope = (bx - ax) / (by - ay);
                float left = Math.Clamp(ax + ((from - ay) * slope) - x0, 0, x1 - x0);
                float right = Math.Clamp(ax + ((to - ay) * slope) - x0, 0, x1 - x0);
                if (left > right)
                    (left, right) = (right, left);
                float height = (to - from) * direction;
                int first = (int)left, last = (int)right;
                if (first == last) {
                    float outside = ((left + right) / 2) - first;
                    row[first] += height * (1 - outside);
                    row[first + 1] += height * outside;
                    continue;
                }
                // Each column the edge crosses takes its share of the height; the area right of the edge carries on.
                float share = height / (right - left);
                for (int x = first; x <= last; x++) {
                    float a = MathF.Max(left, x), b = MathF.Min(right, x + 1);
                    float part = (b - a) * share;
                    float outside = ((a + b) / 2) - x;
                    row[x] += part * (1 - outside);
                    row[x + 1] += part * outside;
                }
            }
            float sum = 0;
            if (_gradientReciprocal != 0) {
                for (int x = 0; x < x1 - x0; x++) {
                    sum += row[x];
                    row[x] = MathF.Min(1, MathF.Abs(sum));
                }
                BlendGradient(row[..(x1 - x0)], 0, x0, y);
                continue;
            }
            for (int x = 0; x < x1 - x0; x++) {
                sum += row[x];
                Blend(x0 + x, y, MathF.Min(1, MathF.Abs(sum)));
            }
        }
    }

    /// <summary>
    /// Fills one row of <see cref="FillPolygon"/> where each of its four samples crosses the outline exactly twice and their
    /// spans share whole pixels, as the general row does, but without writing those shared pixels into the coverage: each
    /// gets 0.25 from every sample there, exactly 1, so only the pixels at the ends go through the coverage, and the run of
    /// whole pixels is blended as the general row would have blended it. A wide fill no longer clears, adds to and scans its
    /// whole width every row. False, and nothing drawn, where the row is not of that kind.
    /// </summary>
    private readonly bool SolidRow(ReadOnlySpan<Vector2> points, ReadOnlySpan<int> row, int y, int x0, int x1, Span<float> crossings) {
        Span<float> starts = stackalloc float[4], ends = stackalloc float[4];
        int lo = int.MinValue, hi = int.MaxValue, first = int.MaxValue, last = 0;
        for (int sample = 0; sample < 4; sample++) {
            float sy = y + ((sample + 0.5f) * 0.25f);
            if (Crossings(points, row, sy, crossings) != 2)
                return false;
            float a = Math.Clamp(crossings[0], x0, x1 + 1);
            float b = Math.Clamp(crossings[1], x0, x1 + 1);
            if (b <= a)
                return false;
            (starts[sample], ends[sample]) = (a, b);
            lo = Math.Max(lo, (int)a + 1);
            hi = Math.Min(hi, (int)b);
            (first, last) = (Math.Min(first, (int)a), Math.Max(last, (int)b));
        }
        // Too few whole pixels to be worth it.
        if (hi - lo < 16)
            return false;
        Span<float> coverage = _coverage;
        for (int sample = 0; sample < 4; sample++) {
            float a = starts[sample], b = ends[sample];
            int ia = (int)a, ib = (int)b;
            coverage[ia] += (ia + 1 - a) * 0.25f;
            AddQuarter(coverage[(ia + 1)..lo]);
            AddQuarter(coverage[hi..ib]);
            coverage[ib] += (b - ib) * 0.25f;
        }
        for (int x = first, stopped = Math.Min(x1, last); x <= stopped; x++) {
            if (x < lo && coverage[x] != 1f) {
                Blend(x, y, MathF.Min(1, coverage[x]));
                continue;
            }
            if (x >= hi) {
                if (coverage[x] != 1f) {
                    Blend(x, y, MathF.Min(1, coverage[x]));
                    continue;
                }
                int tail = coverage[x..(x1 + 1)].IndexOfAnyExcept(1f);
                int stop = tail < 0 ? x1 + 1 : x + tail;
                BlendRun(x, stop, y);
                x = stop - 1;
                continue;
            }
            // A run of whole pixels from here, through the shared ones, to the first pixel after them that is not whole.
            int end = hi;
            if (x < lo) {
                int before = coverage[x..lo].IndexOfAnyExcept(1f);
                if (before >= 0)
                    end = x + before;
            }
            if (end == hi) {
                int after = coverage[hi..(x1 + 1)].IndexOfAnyExcept(1f);
                end = after < 0 ? x1 + 1 : hi + after;
            }
            BlendRun(x, end, y);
            x = end - 1;
        }
        coverage[first..lo].Clear();
        coverage[hi..(last + 1)].Clear();
        return true;
    }

    private static void AddQuarter(Span<float> values) {
        while (Vector128.IsHardwareAccelerated && values.Length >= Vector128<float>.Count) {
            (Vector128.Create<float>(values) + Vector128.Create(0.25f)).CopyTo(values);
            values = values[Vector128<float>.Count..];
        }
        foreach (ref float value in values)
            value += 0.25f;
    }

    // Long outlines are looked through in parts, whose lowest and highest rows say whether any of it matters to a row.
    private const int MaxParts = 128, PartSize = 16;

    /// <summary>The rows each part of a line is in, and how many segments a part has. A part ends at the start of the next.</summary>
    private static int Parts(ReadOnlySpan<Vector2> points, bool closed, Span<Vector2> parts) {
        int segments = closed ? points.Length : points.Length - 1;
        int size = Math.Max(PartSize, (segments + MaxParts - 1) / MaxParts);
        for (int part = 0; part * size < segments; part++) {
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            for (int i = part * size; i <= Math.Min(segments, (part + 1) * size); i++) {
                float y = points[i < points.Length ? i : 0].Y;
                (low, high) = (MathF.Min(low, y), MathF.Max(high, y));
            }
            parts[part] = new(low, high);
        }
        return size;
    }

    /// <summary>The segments looked at and pixels gone over by this thread's polygon fills, but for rows filled in one run, for tests.</summary>
    [ThreadStatic]
    internal static long t_fillWork;

    /// <summary>The pixels this thread's thick strokes worked a coverage out for, for tests.</summary>
    [ThreadStatic]
    internal static long t_strokeWork;

    /// <summary>The segments that a sample of pixel row <paramref name="y"/> may cross; segment i goes from point i to the next, and the last one back to the first.
    /// They are the same down to the last row that ends above <paramref name="next"/>, the first point further down.</summary>
    private static int InRow(ReadOnlySpan<Vector2> points, int y, Span<int> row, ReadOnlySpan<Vector2> parts, int size, ref long work, out float next) {
        int count = 0;
        float above = y, below = y + 1;
        next = float.PositiveInfinity;
        for (int start = 0, part = 0; start < points.Length; start += size, part++) {
            if (parts[part].X > below)
                next = MathF.Min(next, parts[part].X);
            if (parts[part].X > below || parts[part].Y <= above)
                continue;
            int end = Math.Min(points.Length, start + size);
            work += end - start;
            float previous = points[start].Y;
            if (previous > above)
                next = MathF.Min(next, previous);
            for (int i = start + 1; i <= end; i++) {
                float current = points[i < points.Length ? i : 0].Y;
                if (current > above && current < next)
                    next = current;
                if (MathF.Min(previous, current) <= below && MathF.Max(previous, current) > above && count < row.Length)
                    row[count++] = i - 1;
                previous = current;
            }
        }
        return count;
    }

    /// <summary>Where line <paramref name="y"/> crosses the outline, from the left, in pairs.</summary>
    private static int Crossings(ReadOnlySpan<Vector2> points, ReadOnlySpan<int> row, float y, Span<float> crossings) {
        int count = 0;
        foreach (int i in row) {
            Vector2 previous = points[i], point = points[i + 1 < points.Length ? i + 1 : 0];
            if (((previous.Y <= y && point.Y > y) || (point.Y <= y && previous.Y > y)) && count < crossings.Length)
                crossings[count++] = previous.X + ((y - previous.Y) / (point.Y - previous.Y) * (point.X - previous.X));
        }
        // Most rows cross a band twice, where a call to sort costs more than the crossings.
        if (count == 2) {
            if (crossings[1] < crossings[0])
                (crossings[0], crossings[1]) = (crossings[1], crossings[0]);
        }
        else
            crossings[..count].Sort();
        return count & ~1;
    }

    /// <summary>Strokes a segment as a round-capped capsule. Dotted strokes dash along its length.</summary>
    internal readonly void StrokeSegment(float x1, float y1, float x2, float y2, float width, bool dotted, StrokePattern? pattern = null) {
        ReadOnlySpan<Vector2> points = [new(x1, y1), new(x2, y2)];
        StrokePolyline(points, false, width, dotted, pattern);
    }

    /// <summary>
    /// Strokes a solid line whose author gave it corners or ends: its runs, the wedge outside each corner and an open line's ends as
    /// outlines of one winding, filled at once. Only such a line comes here; false, and nothing drawn, for one of very many runs.
    /// </summary>
    internal readonly bool StrokeJoined(ReadOnlySpan<Vector2> points, bool closed, float width, StrokeJoin join, StrokeCap cap) {
        if (width < 1 || points.Length > 1024)
            return false;
        int most = MostEdges(closed ? points.Length : points.Length - 1, join, CapSteps);
        Vector4[]? rented = most > 128 ? ArrayPool<Vector4>.Shared.Rent(most) : null;
        Buffer128<Vector4> buffer = default;
        Span<Vector4> edges = rented ?? (Span<Vector4>)buffer;
        int count = 0;
        AddLine(edges, ref count, points, closed, width / 2, join, cap, CapSteps);
        FillEdges(edges[..count]);
        if (rented is not null)
            ArrayPool<Vector4>.Shared.Return(rented);
        return true;
    }

    /// <summary>
    /// Strokes the dashes of a wide open line, each as an outline of its own with the line's corners, as a browser does: a pixel's
    /// nearest run says little about its dash at a bend tighter than the line is wide. False, and nothing drawn, for a line of very
    /// many runs or dashes.
    /// </summary>
    private readonly bool StrokeWideDashes(ReadOnlySpan<Vector2> points, float width, in StrokeDashes dashes, float length, StrokeJoin join) {
        const int mostEdges = 1 << 13;
        int lengths = dashes.List?.Count ?? 2, steps = Math.Clamp((int)MathF.Sqrt(width * 4), CapSteps, 64);
        float pieces = ((length / dashes.Period) + 2) * ((lengths / 2) + 1);
        if (points.Length > 1024 || !(pieces <= mostEdges))
            return false;
        // Every dash but the first starts in some run, so all of them have no more runs than the line and one each.
        int most = MostEdges(points.Length + (int)pieces, join, steps) + ((int)pieces * 2 * (steps + 1));
        if (most > mostEdges)
            return false;
        Vector4[] edges = ArrayPool<Vector4>.Shared.Rent(most);
        Vector2[] dash = ArrayPool<Vector2>.Shared.Rent(points.Length + 2);
        int count = 0, run = 0;
        float passed = 0, half = width / 2, at = -Modulo(dashes.Offset, dashes.Period);
        for (int k = 0; at < length; k = (k + 2) % lengths) {
            (float on, float off) = dashes.List is { } list ? (list[k], list[k + 1]) : (dashes.On, dashes.Off);
            // A dash of no length shows its caps alone, along the line.
            float start = MathF.Max(at, 0), end = MathF.Min(length, at + (dashes.Cap == StrokeCap.Butt ? on : MathF.Max(on, 0.01f)));
            at += on + off;
            if (end <= start)
                continue;
            while (run < points.Length - 2 && passed + Vector2.Distance(points[run], points[run + 1]) <= start)
                passed += Vector2.Distance(points[run], points[++run]);
            int written = 0, next = run;
            float ahead = passed;
            dash[written++] = On(points, next, start - ahead);
            while (next < points.Length - 2 && ahead + Vector2.Distance(points[next], points[next + 1]) < end) {
                ahead += Vector2.Distance(points[next], points[next + 1]);
                dash[written++] = points[++next];
            }
            dash[written++] = On(points, next, end - ahead);
            AddLine(edges, ref count, dash.AsSpan(0, written), false, half, join, dashes.Cap, steps);
        }
        FillEdges(edges.AsSpan(0, count));
        ArrayPool<Vector4>.Shared.Return(edges);
        ArrayPool<Vector2>.Shared.Return(dash);
        return true;

        static Vector2 On(ReadOnlySpan<Vector2> points, int run, float along) {
            float whole = Vector2.Distance(points[run], points[run + 1]);
            return whole == 0 ? points[run] : Between.Lerp(points[run], points[run + 1], Math.Clamp(along / whole, 0, 1));
        }

        static float Modulo(float value, float by) => value - (MathF.Floor(value / by) * by);
    }

    /// <summary>The pieces of a round corner or end.</summary>
    private const int CapSteps = 8;

    /// <summary>The most edges <see cref="AddLine"/> writes for a line of so many runs.</summary>
    private static int MostEdges(int runs, StrokeJoin join, int capSteps) => (runs * (join == StrokeJoin.Round ? 6 + capSteps : 8)) + (2 * (capSteps + 1));

    /// <summary>Adds a line's runs, the wedge outside each corner and an open line's ends as outlines of one winding.</summary>
    private static void AddLine(Span<Vector4> edges, ref int count, ReadOnlySpan<Vector2> points, bool closed, float half, StrokeJoin join, StrokeCap cap, int capSteps) {
        int runs = closed ? points.Length : points.Length - 1;
        Vector2 before = default, first = default, last = default;
        for (int i = 0; i <= runs; i++) {
            // The run after the last is the first again, for the corner between them.
            if (i == runs && !closed)
                break;
            Vector2 a = points[i % points.Length], b = points[(i + 1) % points.Length], along = b - a;
            float length = along.Length();
            if (length < 1e-4f && i < runs)
                continue;
            along = i == runs ? first : along / length;
            Vector2 side = new Vector2(-along.Y, along.X) * half;
            if (before != default)
                Corner(edges, ref count, a, before, along, half, join, capSteps);
            if (first == default)
                first = along;
            if (i == runs)
                break;
            Add(edges, ref count, a - side, b - side);
            Add(edges, ref count, b - side, b + side);
            Add(edges, ref count, b + side, a + side);
            Add(edges, ref count, a + side, a - side);
            before = last = along;
        }
        if (!closed && first != default && cap != StrokeCap.Butt) {
            Cap(edges, ref count, points[0], -first, half, cap, capSteps);
            Cap(edges, ref count, points[^1], last, half, cap, capSteps);
        }

        static void Add(Span<Vector4> edges, ref int count, Vector2 from, Vector2 to) => edges[count++] = new(from, to.X, to.Y);

        // The wedge between the outer sides of two runs, wound as the runs are.
        static void Corner(Span<Vector4> edges, ref int count, Vector2 at, Vector2 before, Vector2 after, float half, StrokeJoin join, int capSteps) {
            float turn = (before.X * after.Y) - (before.Y * after.X), dot = Vector2.Dot(before, after);
            if (MathF.Abs(turn) < 1e-4f)
                return;
            float outer = turn > 0 ? -half : half;
            Vector2 from = at + (new Vector2(-before.Y, before.X) * outer), to = at + (new Vector2(-after.Y, after.X) * outer);
            if (turn < 0)
                (from, to) = (to, from);
            Add(edges, ref count, at, from);
            // A miter reaches 1 / cos(half the turn) half widths out, and SVG's limit is 4.
            if (join == StrokeJoin.Miter && 1 + dot > 0.125f) {
                Vector2 tip = at + ((((from - at) + (to - at)) / (1 + dot)));
                Add(edges, ref count, from, tip);
                Add(edges, ref count, tip, to);
            }
            else {
                // An arc from one side to the other; the runs of a flattened curve turn too little for one.
                if (join == StrokeJoin.Round && dot < 0.98f) {
                    Vector2 start = from - at, end = to - at;
                    float turned = Angle.Atan2((start.X * end.Y) - (start.Y * end.X), Vector2.Dot(start, end));
                    for (int i = 1; i < capSteps; i++) {
                        (float sin, float cos) = Angle.SinCos(turned * i / capSteps);
                        Vector2 next = at + new Vector2((start.X * cos) - (start.Y * sin), (start.X * sin) + (start.Y * cos));
                        Add(edges, ref count, from, next);
                        from = next;
                    }
                }
                Add(edges, ref count, from, to);
            }
            Add(edges, ref count, to, at);
        }

        static void Cap(Span<Vector4> edges, ref int count, Vector2 at, Vector2 outward, float half, StrokeCap cap, int capSteps) {
            Vector2 side = new(-outward.Y, outward.X), previous = at - (side * half);
            Add(edges, ref count, at, previous);
            if (cap == StrokeCap.Square) {
                Vector2 near = previous + (outward * half), far = near + (side * (2 * half));
                Add(edges, ref count, previous, near);
                Add(edges, ref count, near, far);
                Add(edges, ref count, far, previous = at + (side * half));
                Add(edges, ref count, previous, at);
                return;
            }
            for (int i = 1; i <= capSteps - 1; i++) {
                (float sin, float cos) = Angle.SinCos(MathF.PI * i / (capSteps - 1));
                Vector2 next = at + (outward * (sin * half)) - (side * (cos * half));
                Add(edges, ref count, previous, next);
                previous = next;
            }
            Add(edges, ref count, previous, at);
        }
    }

    /// <summary>
    /// Strokes connected segments as one shape: a pixel takes its largest coverage from any of them and is blended once,
    /// so joints are no darker than the line. The dash pattern continues across vertices.
    /// </summary>
    internal readonly void StrokePolyline(ReadOnlySpan<Vector2> points, bool closed, float width, bool dotted, StrokePattern? pattern = null, StrokeJoin join = StrokeJoin.Round) {
        int segments = closed ? points.Length : points.Length - 1;
        if (segments <= 0)
            return;
        float reach = (MathF.Max(width, 0.5f) / 2) + 0.5f;
        Vector2 low = points[0], high = points[0];
        foreach (Vector2 point in points) {
            low = Vector2.Min(low, point);
            high = Vector2.Max(high, point);
        }
        int x0 = Math.Max(_clipLeft, (int)MathF.Floor(low.X - reach));
        int x1 = Math.Min(_clipRight - 1, (int)MathF.Ceiling(high.X + reach));
        int y0 = Math.Max(_clipTop, (int)MathF.Floor(low.Y - reach));
        int y1 = Math.Min(_clipBottom - 1, (int)MathF.Ceiling(high.Y + reach));
        if (x1 < x0 || y1 < y0)
            return;
        Span<Vector2> parts = stackalloc Vector2[MaxParts];
        Span<float> phases = stackalloc float[MaxParts];
        int size = Parts(points, closed, parts);
        StrokeDashes dashes = StrokeDashes.Of(pattern, width);
        // A pattern of no length is a solid line, as a browser draws it.
        dotted = dotted && dashes.Period > 0 && float.IsFinite(dashes.Period);
        float before = 0;
        for (int i = 0; dotted && i < segments; i++) {
            if (i % size == 0)
                phases[i / size] = before;
            before += Vector2.Distance(points[i], i + 1 < points.Length ? points[i + 1] : points[0]);
        }
        // Dashes cut square have no ink on a line of no length, as in a browser.
        if (dotted && before == 0 && dashes.Cap == StrokeCap.Butt)
            return;
        if (dotted && !closed && width > WideDash && StrokeWideDashes(points, width, dashes, before, join))
            return;
        var walk = new DashWalk(dashes, before, closed);
        Span<float> row = _coverage.Slice(x0, x1 - x0 + 1);
        row.Clear();
        // The spans of the row each segment wrote, so a row blends and clears those, not all between the outermost: a tall
        // frame's rows cost its two sides, not its width.
        Span<int> spans = stackalloc int[2 * MaxRowSpans];
        long work = 0;
        for (int y = y0; y <= y1; y++) {
            int lo = int.MaxValue, hi = -1, count = 0;
            (int From, int To) full = default;
            float phase = 0;
            Vector2 a = points[0];
            for (int i = 0; i < segments; i++) {
                if (i % size == 0) {
                    Vector2 part = parts[i / size];
                    if (y + 0.5f < part.X - reach || y + 0.5f > part.Y + reach) {
                        i += size - 1;
                        continue;
                    }
                    (a, phase) = (points[i], phases[i / size]);
                }
                Vector2 b = i + 1 < points.Length ? points[i + 1] : points[0];
                if (y + 0.5f >= MathF.Min(a.Y, b.Y) - reach && y + 0.5f <= MathF.Max(a.Y, b.Y) + reach) {
                    int from = int.MaxValue, to = -1;
                    if (reach < ThickReach) {
                        SegmentRow(row, ref from, ref to, x0, y + 0.5f, a, b, width, dotted, phase, walk);
                    }
                    else {
                        // Dashes are the nearest run's: how far past its ends a run's own reach depends on the turn there.
                        (float start, float end) = dotted ? (Past(points, closed, i, reach), Past(points, closed, i + 1, reach)) : (reach, reach);
                        ThickRow(row, ref from, ref to, x0, y + 0.5f, a, b, reach, start, end, dotted, phase, walk, ref full, ref work);
                    }
                    if (to >= 0) {
                        (lo, hi) = (Math.Min(lo, from), Math.Max(hi, to));
                        if (count < MaxRowSpans)
                            (spans[2 * count], spans[(2 * count) + 1]) = (from, to);
                        count++;
                        // The whole row is painted: no other run changes it.
                        if (full.From == 0 && full.To > x1 - x0)
                            break;
                    }
                }
                if (dotted)
                    phase += Vector2.Distance(a, b);
                a = b;
            }
            if (hi < 0)
                continue;
            if (count > MaxRowSpans) {
                BlendSpan(row, lo, hi, x0, y);
                continue;
            }
            // Spans in order of their start, overlapping or touching ones joined: each pixel is blended once, as over lo..hi.
            for (int i = 1; i < count; i++) {
                for (int j = i; j > 0 && spans[2 * (j - 1)] > spans[2 * j]; j--) {
                    (spans[2 * (j - 1)], spans[2 * j]) = (spans[2 * j], spans[2 * (j - 1)]);
                    (spans[(2 * (j - 1)) + 1], spans[(2 * j) + 1]) = (spans[(2 * j) + 1], spans[(2 * (j - 1)) + 1]);
                }
            }
            for (int i = 0; i < count;) {
                int from = spans[2 * i], to = spans[(2 * i) + 1];
                for (i++; i < count && spans[2 * i] <= to + 1; i++)
                    to = Math.Max(to, spans[(2 * i) + 1]);
                BlendSpan(row, from, to, x0, y);
            }
        }
        if (work > 0)
            t_strokeWork += work;
    }

    private const int MaxRowSpans = 16;
    // From here on a line's row is worked out by `ThickRow`: a curve's short runs each reach over far more pixels than they are long.
    internal const float ThickWidth = 47;
    // Dashes of a wider line are outlines: in a thinner one the two ways differ by less than a pixel.
    private const float WideDash = 8;
    private const float ThickReach = (ThickWidth / 2) + 0.5f;

    /// <summary>Blends a row's coverage from <paramref name="from"/> to <paramref name="to"/> (row[0] is pixel <paramref name="x0"/>) and clears it.</summary>
    private readonly void BlendSpan(Span<float> row, int from, int to, int x0, int y) {
        Span<float> touched = row[..(to + 1)];
        if (_gradientReciprocal != 0) {
            BlendGradient(touched, from, x0, y);
            touched[from..].Clear();
            return;
        }
        for (int x = from; x < touched.Length; x++) {
            int skip = touched[x..].IndexOfAnyExcept(0f);
            if (skip < 0)
                break;
            x += skip;
            if (touched[x] == 1 && x + 16 < touched.Length && touched[x + 16] == 1) {
                int past = touched[x..].IndexOfAnyExcept(1f);
                int end = past < 0 ? touched.Length : x + past;
                BlendRun(x0 + x, x0 + end, y);
                x = end - 1;
                continue;
            }
            Blend(x0 + x, y, touched[x]);
        }
        touched[from..].Clear();
    }

    private readonly void BlendGradient(ReadOnlySpan<float> touched, int from, int x0, int y) {
        PixelPainter painter = this;
        for (int x = from; x < touched.Length; x++) {
            if (touched[x] <= 0)
                continue;
            float at = Math.Clamp((x0 + x + 0.5f - _gradientLeft) * _gradientReciprocal, 0, 1);
            painter.SetInk(Layout.Themes.OutlineGradient.Between(_gradientFrom, _gradientTo, at));
            painter.Blend(x0 + x, y, touched[x]);
        }
    }

    /// <summary>A dashed line's pattern (<see cref="StrokeDashes"/>) along a line or outline of a known length.</summary>
    private readonly struct DashWalk(StrokeDashes dashes, float length, bool closed) {
        private readonly float _on = dashes.On, _period = dashes.Period, _length = length, _offset = dashes.Offset;
        // A pair's round caps are drawn as half circles; a square cap (and a list's round one) as the dash cut square half the
        // stroke's width further at each end.
        private readonly bool _round = dashes.RoundCaps && dashes.List is null, _closed = closed;
        private readonly float _extend = dashes.Cap == StrokeCap.Butt || (dashes.RoundCaps && dashes.List is null) ? 0 : dashes.Reach;
        private readonly StrokePattern? _list = dashes.List;
        // A list's dashes added up: the ink in one period.
        private readonly float _inked = Dashes(dashes.List, dashes.Cap == StrokeCap.Butt ? 0 : dashes.Reach);

        /// <summary><see cref="Keep"/> gives a cap's coverage, not a share of the line's.</summary>
        internal bool RoundCaps => _round;

        /// <summary>
        /// How much of a pixel's stroke coverage the pattern keeps, 0 to 1. The pixel is <paramref name="position"/> along
        /// the line from its start (before it or past its end where the pixel lies beyond an open end, or beside a
        /// joint) and <paramref name="aside"/> from the center line there; <paramref name="reach"/> is where the stroke's
        /// coverage ends.
        /// </summary>
        internal float Keep(float position, float aside, float reach) {
            if (_closed) {
                // An outline ends where it starts: beside that joint the pattern is the other end's.
                if (position < 0)
                    position += _length;
                else if (position > _length)
                    position -= _length;
            }
            if (_list is { } list) {
                // The share of the pixel's length along the line that dashes cover: any number of them, of any lengths.
                float at = position + _offset + _extend;
                float covered = Math.Clamp(Inked(list, at + 0.5f) - Inked(list, at - 0.5f), 0, 1);
                return _closed ? covered : MathF.Min(covered, Math.Clamp(MathF.Min(position, _length - position) + _extend + 0.5f, 0, 1));
            }
            float shifted = position + _offset + _extend, on = _on + (2 * _extend);
            float within = shifted - (MathF.Floor(shifted / _period) * _period);
            float start = position - within;
            if (!_round) {
                float kept = on >= _period ? 1 : within < on
                    ? Math.Clamp(MathF.Min(within, on - within) + 0.5f, 0, 1)
                    : Math.Clamp(0.5f - MathF.Min(within - on, _period - within), 0, 1);
                // Cut square at an open line's ends (a square cap half the width past them).
                return _closed ? kept : MathF.Min(kept, Math.Clamp(MathF.Min(position, _length - position) + _extend + 0.5f, 0, 1));
            }
            // A dash that would start before the line or past its end is not there; one the end cuts keeps its cap.
            bool here = _closed || (start >= 0 && start <= _length);
            if (within <= _on)
                return here ? 1 : 0;
            float back = here ? within - _on : float.PositiveInfinity;
            float ahead = _closed || (start + _period >= 0 && start + _period <= _length) ? _period - within : float.PositiveInfinity;
            float along = MathF.Min(back, ahead);
            // The cap: a half circle around the dash's end.
            return float.IsFinite(along) ? Math.Clamp(reach - MathF.Sqrt((along * along) + (aside * aside)), 0, 1) : 0;
        }

        /// <summary>How much of the pattern, repeated from 0 on (and before it), is dash between 0 and <paramref name="at"/>.</summary>
        private float Inked(in StrokePattern list, float at) {
            float periods = MathF.Floor(at / _period), rest = at - (periods * _period), inked = periods * _inked;
            for (int i = 0; i < list.Count && rest > 0; i++) {
                // A dash grows by its caps into the gap after it, a gap shrinks by as much.
                float length = i % 2 == 0 ? Grown(list, i, _extend) : list[i] - (Grown(list, i - 1, _extend) - list[i - 1]);
                if (i % 2 == 0)
                    inked += MathF.Min(length, rest);
                rest -= length;
            }
            return inked;
        }

        /// <summary>Dash <paramref name="i"/> with its caps, <paramref name="extend"/> at each end, no longer than it and its gap.</summary>
        private static float Grown(in StrokePattern list, int i, float extend) =>
            extend == 0 ? list[i] : MathF.Min(list[i] + (2 * extend), list[i] + (i + 1 < list.Count ? list[i + 1] : 0));

        private static float Dashes(StrokePattern? list, float extend) {
            float total = 0;
            for (int i = 0; list is { } given && i < given.Count; i += 2)
                total += Grown(given, i, extend);
            return total;
        }
    }

    /// <summary>How far past point <paramref name="i"/> a dashed line's runs there still draw: to the end of the corner's outer side, or of an open end's cap.</summary>
    private static float Past(ReadOnlySpan<Vector2> points, bool closed, int i, float reach) {
        if (!closed && (i == 0 || i == points.Length - 1))
            return reach;
        Vector2 at = points[i % points.Length];
        Vector2 before = at - points[(i + points.Length - 1) % points.Length], after = points[(i + 1) % points.Length] - at;
        float lengths = before.Length() * after.Length();
        // Points in one place have no direction; a turn of a right angle or more goes round the whole corner.
        return lengths < 1e-6f || Vector2.Dot(before, after) <= 0 ? reach
            : MathF.Min(reach, (reach * MathF.Abs((before.X * after.Y) - (before.Y * after.X)) / lengths) + 1);
    }

    /// <summary>
    /// As <see cref="SegmentRow"/>, for a line far wider than its runs are long: only the pixels inside the capsule are looked at, and
    /// of those not the ones that have all the coverage the line can give, so the work follows the pixels painted. The pixels are the
    /// same. A dashed run ends <paramref name="before"/> and <paramref name="after"/> its ends, where its neighbors' dashes begin.
    /// </summary>
    private static void ThickRow(Span<float> row, ref int low, ref int high, int x0, float py, Vector2 start, Vector2 end, float reach,
        float before, float after, bool dotted, float phase, in DashWalk walk, ref (int From, int To) full, ref long work) {
        float dx = end.X - start.X, dy = end.Y - start.Y;
        float lengthSquared = (dx * dx) + (dy * dy), length = MathF.Sqrt(lengthSquared);
        (float from, float to) = Across(py, start, end, length, reach);
        if (dotted && length > 0) {
            // Between the lines square to the run at its two ends.
            float past = ((py - start.Y) * dy) / length;
            if (MathF.Abs(dx) > 0.0001f * length) {
                float first = start.X + ((-before - past) * length / dx), last = start.X + ((length + after - past) * length / dx);
                (from, to) = (MathF.Max(from, MathF.Min(first, last)), MathF.Min(to, MathF.Max(first, last)));
            }
            else if (past < -before || past > length + after)
                return;
        }
        if (!(from <= to))
            return;
        int xa = Math.Max(0, (int)MathF.Floor(from) - 1 - x0);
        int xb = Math.Min(row.Length - 1, (int)MathF.Ceiling(to) + 1 - x0);
        if (xb < xa)
            return;
        low = Math.Min(low, xa);
        high = Math.Max(high, xb);
        if (!dotted) {
            // Two pixels in from the line's sides nothing is left to work out.
            (float inner, float outer) = Across(py, start, end, length, reach - 2);
            int left = inner <= outer ? Math.Max(xa, (int)MathF.Ceiling(inner) - x0) : 0, right = inner <= outer ? Math.Min(xb, (int)MathF.Floor(outer) - 1 - x0) : -1;
            if (left <= right && (left < full.From || right >= full.To)) {
                if (left > full.To || right + 1 < full.From) {
                    row[left..(right + 1)].Fill(1);
                    work += right + 1 - left;
                    if (right + 1 - left > full.To - full.From)
                        full = (left, right + 1);
                }
                else {
                    if (left < full.From)
                        row[left..full.From].Fill(1);
                    if (right >= full.To)
                        row[full.To..(right + 1)].Fill(1);
                    work += Math.Max(0, full.From - left) + Math.Max(0, right + 1 - full.To);
                    full = (Math.Min(left, full.From), Math.Max(right + 1, full.To));
                }
            }
        }
        for (int x = xa; x <= xb; x++) {
            if (row[x] == 1 && (x = PastFull(row, x, xb, ref full)) > xb)
                break;
            if (!dotted && lengthSquared != 0 && Vector128.IsHardwareAccelerated && x + 4 <= row.Length) {
                Vector128<float> px = Vector128.ConvertToSingle(Vector128.Create(x0 + x) + Vector128.Create(0, 1, 2, 3)) + Vector128.Create(0.5f);
                Vector128<float> t4 = Vector128.Min(Vector128.Max((((px - Vector128.Create(start.X)) * Vector128.Create(dx)) + Vector128.Create((py - start.Y) * dy)) / Vector128.Create(lengthSquared), Vector128<float>.Zero), Vector128<float>.One);
                Vector128<float> ex4 = px - (Vector128.Create(start.X) + (t4 * Vector128.Create(dx)));
                Vector128<float> ey4 = Vector128.Create(py) - (Vector128.Create(start.Y) + (t4 * Vector128.Create(dy)));
                Vector128<float> cover = Vector128.Min(Vector128.Max(Vector128.Create(reach) - Vector128.Sqrt((ex4 * ex4) + (ey4 * ey4)), Vector128<float>.Zero), Vector128<float>.One);
                Span<float> target = row.Slice(x, 4);
                Vector128.Max(Vector128.Create<float>(target), cover).CopyTo(target);
                x += 3;
                work += 4;
                high = Math.Max(high, x);
                continue;
            }
            work++;
            float at = x0 + x + 0.5f;
            float along = lengthSquared == 0 ? 0 : (((at - start.X) * dx) + ((py - start.Y) * dy)) / lengthSquared;
            float t = Math.Clamp(along, 0, 1);
            float ex = at - (start.X + (t * dx)), ey = py - (start.Y + (t * dy));
            float coverage = Math.Clamp(reach - MathF.Sqrt((ex * ex) + (ey * ey)), 0, 1);
            if (dotted && coverage > 0) {
                float ax = at - (start.X + (along * dx)), ay = py - (start.Y + (along * dy));
                float kept = walk.Keep((along * length) + phase, MathF.Sqrt((ax * ax) + (ay * ay)), reach);
                coverage = walk.RoundCaps ? MathF.Min(coverage, kept) : coverage * kept;
            }
            row[x] = MathF.Max(row[x], coverage);
        }
    }

    /// <summary>Where a row crosses a capsule: on the circle round either end, or on a side where that lies between them. From is past to when it doesn't.</summary>
    private static (float From, float To) Across(float py, Vector2 start, Vector2 end, float length, float reach) {
        float dx = end.X - start.X, dy = end.Y - start.Y;
        float from = float.PositiveInfinity, to = float.NegativeInfinity;
        Circle(start);
        Circle(end);
        if (MathF.Abs(dy) > 0.0001f) {
            float center = start.X + ((py - start.Y) * dx / dy), span = reach * length / MathF.Abs(dy);
            Side(center - span);
            Side(center + span);
        }
        else if (MathF.Abs(py - start.Y) <= reach) {
            from = MathF.Min(from, MathF.Min(start.X, end.X));
            to = MathF.Max(to, MathF.Max(start.X, end.X));
        }
        return (from, to);

        void Circle(Vector2 at) {
            float across = (reach * reach) - ((py - at.Y) * (py - at.Y));
            if (across < 0)
                return;
            across = MathF.Sqrt(across);
            (from, to) = (MathF.Min(from, at.X - across), MathF.Max(to, at.X + across));
        }

        void Side(float x) {
            float along = ((x - start.X) * dx) + ((py - start.Y) * dy);
            if (along >= 0 && along <= length * length)
                (from, to) = (MathF.Min(from, x), MathF.Max(to, x));
        }
    }

    /// <summary>The first pixel after <paramref name="x"/>, up to one past <paramref name="last"/>, without full coverage. The row's longest run of full ones is kept, so that it is gone over once.</summary>
    private static int PastFull(ReadOnlySpan<float> row, int x, int last, ref (int From, int To) full) {
        int from = x;
        if (x >= full.From && x < full.To && ((x = full.To) > last || row[x] != 1))
            return x;
        int past = row[x..(last + 1)].IndexOfAnyExcept(1f), to = past < 0 ? last + 1 : x + past;
        if (from <= full.To && to >= full.From)
            full = (Math.Min(from, full.From), Math.Max(to, full.To));
        else if (to - from > full.To - full.From)
            full = (from, to);
        return to;
    }

    /// <summary>Raises a row's coverage (row[0] is pixel <paramref name="x0"/>) to a capsule's where that is larger.</summary>
    private static void SegmentRow(Span<float> row, ref int low, ref int high, int x0, float py, Vector2 start, Vector2 end, float width, bool dotted, float phase, in DashWalk walk) {
        float reach = (MathF.Max(width, 0.5f) / 2) + 0.5f;
        float thin = MathF.Min(1, width);
        float dx = end.X - start.X, dy = end.Y - start.Y;
        float lengthSquared = (dx * dx) + (dy * dy);
        float length = MathF.Sqrt(lengthSquared);
        float from = MathF.Min(start.X, end.X) - reach, to = MathF.Max(start.X, end.X) + reach;
        if (MathF.Abs(dy) > 0.0001f) {
            float center = start.X + ((py - start.Y) * dx / dy);
            float span = reach * length / MathF.Abs(dy);
            from = MathF.Max(from, center - span);
            to = MathF.Min(to, center + span);
        }
        int xa = Math.Max(0, (int)MathF.Floor(from) - x0);
        int xb = Math.Min(row.Length - 1, (int)MathF.Ceiling(to) - x0);
        if (xb < xa)
            return;
        low = Math.Min(low, xa);
        high = Math.Max(high, xb);
        // Four pixels at a time with the scalar code's operations in its order, so the pixels are the same. Pixels past xb
        // are out of reach and get zero.
        if (!dotted && lengthSquared != 0 && Vector128.IsHardwareAccelerated && xa + (((xb - xa) / 4) * 4) + 4 <= row.Length) {
            Vector128<int> index = Vector128.Create(0, 1, 2, 3);
            Vector128<float> sx = Vector128.Create(start.X), vdx = Vector128.Create(dx), vdy = Vector128.Create(dy);
            Vector128<float> along0 = Vector128.Create((py - start.Y) * dy);
            for (int x = xa; x <= xb; x += 4) {
                Vector128<float> px = Vector128.ConvertToSingle(Vector128.Create(x0 + x) + index) + Vector128.Create(0.5f);
                Vector128<float> t = Vector128.Min(Vector128.Max((((px - sx) * vdx) + along0) / Vector128.Create(lengthSquared), Vector128<float>.Zero), Vector128<float>.One);
                Vector128<float> ex = px - (sx + (t * vdx));
                Vector128<float> ey = Vector128.Create(py) - (Vector128.Create(start.Y) + (t * vdy));
                Vector128<float> cover = Vector128.Min(Vector128.Max(Vector128.Create(reach) - Vector128.Sqrt((ex * ex) + (ey * ey)), Vector128<float>.Zero), Vector128<float>.One) * Vector128.Create(thin);
                Span<float> target = row.Slice(x, 4);
                Vector128.Max(Vector128.Create<float>(target), cover).CopyTo(target);
            }
            high = Math.Max(high, xa + (((xb - xa) / 4) * 4) + 4 - 1);
            return;
        }
        for (int x = xa; x <= xb; x++) {
            float px = x0 + x + 0.5f;
            float along = lengthSquared == 0 ? 0 : (((px - start.X) * dx) + ((py - start.Y) * dy)) / lengthSquared;
            float t = Math.Clamp(along, 0, 1);
            float ex = px - (start.X + (t * dx));
            float ey = py - (start.Y + (t * dy));
            float coverage = Math.Clamp(reach - MathF.Sqrt((ex * ex) + (ey * ey)), 0, 1) * thin;
            if (dotted && coverage > 0) {
                // The position runs on past both ends: beside a joint the pattern is the neighbor's there, or this end's
                // dash would fill its gap, and past an open end a dash's cap ends where the dash does.
                float ax = px - (start.X + (along * dx)), ay = py - (start.Y + (along * dy));
                float kept = walk.Keep((along * length) + phase, MathF.Sqrt((ax * ax) + (ay * ay)), reach);
                // A round cap is the stroke's own coverage around the dash's end; a square cut is a share of the line's.
                coverage = walk.RoundCaps ? MathF.Min(coverage, kept * thin) : coverage * kept;
            }
            row[x] = MathF.Max(row[x], coverage);
        }
    }

    /// <summary>Writes an elliptical arc (and optionally its center first) into <paramref name="points"/>; returns the count.</summary>
    internal static int Arc(Span<Vector2> points, float cx, float cy, float rx, float ry, double start, double sweep, bool center) {
        int count = 0;
        if (center)
            points[count++] = new Vector2(cx, cy);
        int capacity = points.Length - count;
        double perimeter = Math.Abs(sweep) * Math.Max(rx, ry);
        int steps = Math.Clamp((int)Math.Ceiling(perimeter / 2.5), 8, capacity - 1);
        if (steps <= ArcSteps.MaxSteps && ArcSteps.TryWrite(points, count, cx, cy, rx, ry, start, sweep, steps))
            return count + steps + 1;
        for (int step = 0; step <= steps; step++) {
            (double sine, double cosine) = Math.SinCos(start + (sweep * step / steps));
            points[count++] = new Vector2(cx + (float)(rx * cosine), cy + (float)(ry * sine));
        }
        return count;
    }

    /// <summary>
    /// The sine and cosine of every step of an arc, kept for the last few starts, sweeps and step counts: a drawing's
    /// rounded corners repeat a handful of them thousands of times. They are the same doubles <c>Math.SinCos</c> gives
    /// for the same angle. The slots are one fixed block of native memory for the process, taken when the type is first
    /// used, so neither a hit nor a miss allocates and what drawing allocates never depends on what ran before. One
    /// thread at a time uses them; another, or an arc of more than <see cref="MaxSteps"/> steps, works its angles out.
    /// </summary>
    private static unsafe class ArcSteps {
        private const int Slots = 8;
        /// <summary>The most steps a slot holds: a full circle of radius 49, or a quarter of one of radius 199.</summary>
        internal const int MaxSteps = 127;
        private const int SlotValues = 2 * (MaxSteps + 1);

        private struct Key {
            public double Start, Sweep;
            // Zero while a slot is empty; an arc has at least 8 steps.
            public int Steps;
        }

        private static readonly Key* s_keys = (Key*)NativeMemory.AllocZeroed(Slots, (nuint)sizeof(Key));
        private static readonly double* s_values = (double*)NativeMemory.Alloc(Slots * SlotValues, sizeof(double));
        private static int s_next, s_busy;

        /// <summary>
        /// Writes the arc's points at <paramref name="count"/>, as <see cref="Arc"/> works them out, from the kept values; false
        /// when another thread is using them.
        /// </summary>
        internal static bool TryWrite(Span<Vector2> points, int count, float cx, float cy, float rx, float ry, double start, double sweep, int steps) {
            if (Interlocked.CompareExchange(ref s_busy, 1, 0) != 0)
                return false;
            try {
                double* unit = null;
                for (int i = 0; i < Slots; i++) {
                    Key* key = s_keys + i;
                    if (key->Steps == steps && Bits(key->Start) == Bits(start) && Bits(key->Sweep) == Bits(sweep)) {
                        unit = s_values + (i * SlotValues);
                        break;
                    }
                }
                if (unit is null) {
                    int slot = s_next;
                    s_next = (slot + 1) % Slots;
                    unit = s_values + (slot * SlotValues);
                    for (int step = 0; step <= steps; step++)
                        (unit[2 * step], unit[(2 * step) + 1]) = Math.SinCos(start + (sweep * step / steps));
                    s_keys[slot] = new Key { Start = start, Sweep = sweep, Steps = steps };
                }
                for (int step = 0; step <= steps; step++)
                    points[count++] = new Vector2(cx + (float)(rx * unit[(2 * step) + 1]), cy + (float)(ry * unit[2 * step]));
            }
            finally {
                // Released whatever happens, or every later arc would work its angles out.
                Volatile.Write(ref s_busy, 0);
            }
            return true;
        }

        private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);
    }
}
