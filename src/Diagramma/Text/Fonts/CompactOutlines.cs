using System.Numerics;
using System.Runtime.CompilerServices;
using static Diagramma.Text.Fonts.OpenTypeFont;

namespace Diagramma.Text.Fonts;

/// <summary>
/// The outlines of an OpenType font with cubic curves (Adobe Technical Notes 5176, the CFF format, and 5177, Type 2 charstrings). Hints
/// are read over: a picture is drawn with smooth edges at its own size.
/// </summary>
internal sealed class CompactOutlines {
    private const int MaxDepth = 10, MaxStack = 64, MaxOperators = 1 << 16;

    private readonly int _end;
    private readonly Index _glyphs, _shared;
    /// <summary>The subroutines of each part of a font for many scripts; of the one part of any other.</summary>
    private readonly Index[] _own;
    private readonly int _parts;

    /// <summary>A list of byte strings: how many, how wide their offsets are, where the offsets are, and where the strings start.</summary>
    private readonly record struct Index(int Count, int Width, int Offsets, int Strings) {
        internal int Offset(ReadOnlySpan<byte> file, int i) {
            int value = 0;
            for (int at = Offsets + (i * Width), end = at + Width; at < end; at++)
                value = (value << 8) | U8(file, at);
            return value;
        }

        internal Range this[ReadOnlySpan<byte> file, int i, int limit] {
            get {
                if ((uint)i >= (uint)Count)
                    return default;
                long from = (long)Strings + Offset(file, i), to = (long)Strings + Offset(file, i + 1);
                return from >= Offsets && to > from && to <= limit ? new((int)from, (int)to) : default;
            }
        }

        internal int End(ReadOnlySpan<byte> file) => Count == 0 ? Offsets : (int)Math.Clamp((long)Strings + Offset(file, Count), Offsets, int.MaxValue / 2);
    }

    internal CompactOutlines(ReadOnlySpan<byte> file, Table table) {
        _end = table.End;
        Index names = ReadIndex(file, table.Start + U8(file, table.Start + 2));
        Index tops = ReadIndex(file, names.End(file));
        Index strings = ReadIndex(file, tops.End(file));
        _shared = ReadIndex(file, strings.End(file));
        Range top = tops[file, 0, _end];
        _glyphs = ReadIndex(file, table.Start + (int)Entry(file, top, 17));
        if (_glyphs.Count == 0)
            throw new InvalidDataException("The font has no outlines that can be read.");
        if (Entry(file, top, 0x0C25) is > 0 and var parts) {
            _parts = table.Start + (int)parts;
            Index dictionaries = ReadIndex(file, table.Start + (int)Entry(file, top, 0x0C24));
            _own = new Index[Math.Min(dictionaries.Count, 256)];
            for (int i = 0; i < _own.Length; i++)
                _own[i] = Subroutines(file, table.Start, dictionaries[file, i, _end]);
        }
        else
            _own = [Subroutines(file, table.Start, top)];
    }

    // The private dictionary says where its subroutines are, from its own start.
    private Index Subroutines(ReadOnlySpan<byte> file, int start, Range dictionary) {
        int length = (int)Entry(file, dictionary, 18, 0), at = start + (int)Entry(file, dictionary, 18, 1);
        if (length <= 0 || at < start || at > _end - length)
            return default;
        return Entry(file, new(at, at + length), 19) is > 0 and var offset ? ReadIndex(file, at + (int)offset) : default;
    }

    private Index ReadIndex(ReadOnlySpan<byte> file, int at) {
        int count = at < _end ? U16(file, at) : 0, width = U8(file, at + 2);
        return count == 0 || width is 0 or > 4 ? new(0, 1, at + 2, at + 2) : new(count, width, at + 3, at + 2 + ((count + 1) * width));
    }

    /// <summary>A number of a dictionary, by its key: the last one before the key, or the one at a place.</summary>
    private static double Entry(ReadOnlySpan<byte> file, Range range, int key, int place = -1) {
        ReadOnlySpan<byte> data = file[range];
        Span<double> values = stackalloc double[48];
        int count = 0;
        for (int at = 0; at < data.Length;) {
            byte b = data[at++];
            double value;
            switch (b) {
                case <= 21:
                    int found = b == 12 ? 0x0C00 | U8(data, at++) : b;
                    if (found == key) {
                        int wanted = place < 0 ? count - 1 : place;
                        return (uint)wanted < (uint)count && Math.Abs(values[wanted]) < int.MaxValue / 4 ? values[wanted] : 0;
                    }
                    count = 0;
                    continue;
                case 28:
                    value = S16(data, at);
                    at += 2;
                    break;
                case 29:
                    value = (int)U32(data, at);
                    at += 4;
                    break;
                case 30:
                    // A number with a fraction, of half bytes that end with 15: no key read here has one.
                    while (at < data.Length && (data[at] & 15) != 15 && data[at] >> 4 != 15)
                        at++;
                    at++;
                    value = 0;
                    break;
                case >= 32 and <= 246:
                    value = b - 139;
                    break;
                case >= 247 and <= 250:
                    value = ((b - 247) * 256) + U8(data, at++) + 108;
                    break;
                case >= 251 and <= 254:
                    value = (-(b - 251) * 256) - U8(data, at++) - 108;
                    break;
                default:
                    continue;
            }
            if (count < values.Length)
                values[count++] = value;
        }
        return 0;
    }

    // A glyph without ink has a width and an end, or the end alone.
    internal bool HasInk(ReadOnlySpan<byte> file, int glyph) => file[_glyphs[file, glyph, _end]].Length > 6;

    internal void Draw(ReadOnlySpan<byte> file, int glyph, ref GlyphPen pen) {
        var run = new Run { Shared = _shared, Own = Part(file, glyph), Operators = MaxOperators };
        Execute(file, file[_glyphs[file, glyph, _end]], ref run, ref pen, 0);
    }

    private Index Part(ReadOnlySpan<byte> file, int glyph) {
        int part = 0;
        if (_parts != 0 && U8(file, _parts) == 0)
            part = U8(file, _parts + 1 + glyph);
        else if (_parts != 0) {
            int low = 0, high = U16(file, _parts + 1) - 1;
            while (low < high) {
                int middle = (low + high + 1) >> 1;
                if (U16(file, _parts + 3 + (middle * 3)) <= glyph)
                    low = middle;
                else
                    high = middle - 1;
            }
            part = U8(file, _parts + 5 + (low * 3));
        }
        return (uint)part < (uint)_own.Length ? _own[part] : default;
    }

    [InlineArray(MaxStack)]
    private struct Values {
        private float _first;
    }

    /// <summary>What a glyph's program knows while it runs.</summary>
    private struct Run {
        internal Values Stack;
        internal Index Shared, Own;
        internal Vector2 At;
        internal int Count, Stems, Operators;
        internal bool HasWidth;

        internal void Push(float value) {
            if (Count < MaxStack)
                Stack[Count++] = value;
        }

        /// <summary>The values of the first operator that empties the stack may have the glyph's width before them.</summary>
        internal void Width(bool isThere) {
            if (!HasWidth && isThere && Count > 0) {
                ((Span<float>)Stack)[1..Count].CopyTo(Stack);
                Count--;
            }
            HasWidth = true;
        }
    }

    /// <summary>Runs a program or a subroutine. True when the glyph has ended.</summary>
    private bool Execute(ReadOnlySpan<byte> file, ReadOnlySpan<byte> code, ref Run run, ref GlyphPen pen, int depth) {
        for (int at = 0; at < code.Length;) {
            byte b = code[at++];
            switch (b) {
                case >= 32 and <= 246:
                    run.Push(b - 139);
                    continue;
                case >= 247 and <= 250:
                    run.Push(((b - 247) * 256) + U8(code, at++) + 108);
                    continue;
                case >= 251 and <= 254:
                    run.Push((-(b - 251) * 256) - U8(code, at++) - 108);
                    continue;
                case 255:
                    run.Push((int)U32(code, at) / 65536f);
                    at += 4;
                    continue;
                case 28:
                    run.Push(S16(code, at));
                    at += 2;
                    continue;
            }
            if (run.Operators-- <= 0)
                return true;
            ReadOnlySpan<float> v = run.Stack[..run.Count];
            switch (b) {
                case 1 or 3 or 18 or 23 or 19 or 20:
                    // Stems, and the masks that say which of them count.
                    run.Width((run.Count & 1) != 0);
                    run.Stems += run.Count / 2;
                    if (b is 19 or 20)
                        at += (run.Stems + 7) / 8;
                    break;
                case 21 or 22 or 4:
                    run.Width(run.Count > (b == 21 ? 2 : 1));
                    v = run.Stack[..run.Count];
                    if (v.Length >= (b == 21 ? 2 : 1)) {
                        run.At += b switch { 21 => new(v[0], v[1]), 22 => new(v[0], 0), _ => new(0, v[0]) };
                        pen.MoveTo(run.At);
                    }
                    break;
                case 5:
                    Lines(ref run, ref pen, v);
                    break;
                case 6 or 7:
                    for (int i = 0; i < v.Length; i++)
                        Line(ref run, ref pen, ((i & 1) == 0) == (b == 6) ? new(v[i], 0) : new(0, v[i]));
                    break;
                case 8:
                    Curves(ref run, ref pen, v);
                    break;
                case 24 when v.Length >= 2:
                    Curves(ref run, ref pen, v[..^2]);
                    Lines(ref run, ref pen, v[^2..]);
                    break;
                case 25 when v.Length >= 6:
                    Lines(ref run, ref pen, v[..^6]);
                    Curves(ref run, ref pen, v[^6..]);
                    break;
                case 26 or 27: {
                    // Curves that start and end upright (26) or level (27); one more value turns the first start.
                    bool upright = b == 26;
                    float turn = 0;
                    if ((v.Length & 1) != 0) {
                        turn = v[0];
                        v = v[1..];
                    }
                    for (; v.Length >= 4; v = v[4..], turn = 0)
                        Curve(ref run, ref pen, upright ? new(turn, v[0]) : new(v[0], turn), new(v[1], v[2]), upright ? new(0, v[3]) : new(v[3], 0));
                    break;
                }
                case 30 or 31: {
                    // Curves that start upright (30) or level (31) and end the other way, in turns; one more value turns the last end.
                    bool level = b == 31;
                    for (; v.Length >= 4; v = v[4..], level = !level) {
                        float turn = v.Length == 5 ? v[4] : 0;
                        Curve(ref run, ref pen, level ? new(v[0], 0) : new(0, v[0]), new(v[1], v[2]), level ? new(turn, v[3]) : new(v[3], turn));
                    }
                    break;
                }
                case 10 or 29: {
                    Index list = b == 10 ? run.Own : run.Shared;
                    if (run.Count == 0 || depth == MaxDepth)
                        return true;
                    int number = (int)run.Stack[--run.Count] + (list.Count < 1240 ? 107 : list.Count < 33900 ? 1131 : 32768);
                    if (Execute(file, file[list[file, number, _end]], ref run, ref pen, depth + 1))
                        return true;
                    continue;
                }
                case 11:
                    return false;
                case 14:
                    return true;
                case 12:
                    Flex(ref run, ref pen, U8(code, at++), v);
                    break;
            }
            run.Count = 0;
        }
        return false;
    }

    /// <summary>Two curves in one operator, which a small size may draw as a line: here they are always curves.</summary>
    private static void Flex(ref Run run, ref GlyphPen pen, byte kind, ReadOnlySpan<float> v) {
        switch (kind) {
            case 34 when v.Length >= 7:
                Curve(ref run, ref pen, new(v[0], 0), new(v[1], v[2]), new(v[3], 0));
                Curve(ref run, ref pen, new(v[4], 0), new(v[5], -v[2]), new(v[6], 0));
                break;
            case 35 when v.Length >= 12:
                Curves(ref run, ref pen, v[..12]);
                break;
            case 36 when v.Length >= 9:
                Curve(ref run, ref pen, new(v[0], v[1]), new(v[2], v[3]), new(v[4], 0));
                Curve(ref run, ref pen, new(v[5], 0), new(v[6], v[7]), new(v[8], -(v[1] + v[3] + v[7])));
                break;
            case 37 when v.Length >= 11:
                Vector2 sum = new(v[0] + v[2] + v[4] + v[6] + v[8], v[1] + v[3] + v[5] + v[7] + v[9]);
                Curve(ref run, ref pen, new(v[0], v[1]), new(v[2], v[3]), new(v[4], v[5]));
                Curve(ref run, ref pen, new(v[6], v[7]), new(v[8], v[9]), MathF.Abs(sum.X) > MathF.Abs(sum.Y) ? new(v[10], -sum.Y) : new(-sum.X, v[10]));
                break;
        }
    }

    private static void Lines(ref Run run, ref GlyphPen pen, ReadOnlySpan<float> v) {
        for (; v.Length >= 2; v = v[2..])
            Line(ref run, ref pen, new(v[0], v[1]));
    }

    private static void Curves(ref Run run, ref GlyphPen pen, ReadOnlySpan<float> v) {
        for (; v.Length >= 6; v = v[6..])
            Curve(ref run, ref pen, new(v[0], v[1]), new(v[2], v[3]), new(v[4], v[5]));
    }

    private static void Line(ref Run run, ref GlyphPen pen, Vector2 by) => pen.LineTo(run.At += by);

    private static void Curve(ref Run run, ref GlyphPen pen, Vector2 first, Vector2 second, Vector2 end) {
        first += run.At;
        second += first;
        run.At = second + end;
        pen.CubicTo(first, second, run.At);
    }
}
