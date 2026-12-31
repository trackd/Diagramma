using System.Buffers.Binary;
using System.Numerics;

namespace Diagramma.Text.Fonts;

/// <summary>
/// What drawing a line needs of an OpenType or TrueType font: which glyph a character has, how wide it is, and its outline. The tables are
/// those of the OpenType specification 1.9.1. Everything is read from the file's bytes when it is asked for, and allocates nothing. A place
/// outside the file reads as 0, so a broken font draws wrong glyphs and does not throw.
/// </summary>
internal sealed class OpenTypeFont {
    private const int MaxDepth = 6, MaxComponents = 256;

    private readonly ReadOnlyMemory<byte> _data;
    private readonly Table _cmap, _hmtx, _loca, _glyf;
    private readonly CompactOutlines? _compact;
    private readonly int _glyphs, _advances, _cmapFormat;
    private readonly bool _longOffsets;
    private readonly ushort[] _ascii = new ushort[128];

    /// <summary>A part of the file, inside it.</summary>
    internal readonly record struct Table(int Start, int Length) {
        internal int End => Start + Length;
    }

    internal OpenTypeFont(ReadOnlyMemory<byte> data, int index) {
        _data = data;
        ReadOnlySpan<byte> file = data.Span;
        int start = 0;
        if (Is(file, 0, "wOFF"u8) || Is(file, 0, "wOF2"u8))
            throw new InvalidDataException("This is a web font (WOFF). Give the .ttf or .otf file that it was made from.");
        if (Is(file, 0, "ttcf"u8)) {
            uint count = U32(file, 8);
            if ((uint)index >= count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"The collection has {count} fonts, numbered from 0.");
            start = Offset(U32(file, 12 + (index * 4)));
        }
        else if (index != 0) {
            throw new ArgumentOutOfRangeException(nameof(index), index, "The file has one font, which is number 0.");
        }

        if (U32(file, start) is not (0x00010000 or 0x74727565 or 0x4F54544F))
            throw new InvalidDataException("This is not a TrueType or OpenType font.");

        Table head = Find(file, start, "head"u8), hhea = Find(file, start, "hhea"u8), maxp = Find(file, start, "maxp"u8);
        UnitsPerEm = U16(file, head.Start + 18);
        if (head.Length < 54 || hhea.Length < 36 || maxp.Length < 6 || UnitsPerEm is < 16 or > 16384)
            throw new InvalidDataException("The font has no head, hhea or maxp table that can be read.");
        _longOffsets = U16(file, head.Start + 50) != 0;
        _glyphs = U16(file, maxp.Start + 4);
        _hmtx = Find(file, start, "hmtx"u8);
        _advances = Math.Min(U16(file, hhea.Start + 34), _hmtx.Length / 4);
        _loca = Find(file, start, "loca"u8);
        _glyf = Find(file, start, "glyf"u8);
        if (_glyf.Length == 0) {
            Table compact = Find(file, start, "CFF "u8);
            if (compact.Length == 0)
                throw new InvalidDataException("The font has no outlines that can be drawn: it has pictures only, or is a variable font in the CFF2 format.");
            _compact = new CompactOutlines(file, compact);
        }
        if (_advances == 0 || (_cmap = Characters(file, Find(file, start, "cmap"u8))).Length == 0)
            throw new InvalidDataException("The font does not say which characters it has.");
        _cmapFormat = U16(file, _cmap.Start);

        float ascent = S16(file, hhea.Start + 4), descent = -S16(file, hhea.Start + 6);
        (Ascent, Descent) = ascent + descent > 0 ? (ascent / UnitsPerEm, descent / UnitsPerEm) : (0.905f, 0.212f);
        IsFixedPitch = U32(file, Find(file, start, "post"u8) is { Length: >= 16 } post ? post.Start + 12 : -1) != 0;
        Name = ReadName(file, Find(file, start, "name"u8));
        for (int i = ' '; i < _ascii.Length; i++)
            _ascii[i] = (ushort)Lookup(file, i);
    }

    internal int UnitsPerEm { get; }
    /// <summary>How far the font reaches over and under the baseline, in em.</summary>
    internal float Ascent { get; }
    internal float Descent { get; }
    internal bool IsFixedPitch { get; }
    /// <summary>The name of the family, of letters, digits, blanks and <c>-_.</c> only; empty when the file has none.</summary>
    internal string Name { get; }

    /// <summary>The glyph of a character, or 0 when the font has none.</summary>
    internal int Glyph(int character) => (uint)character < 128 ? _ascii[character] : Lookup(_data.Span, character);

    /// <summary>The advance of a glyph in em.</summary>
    internal float Advance(int glyph) => U16(_data.Span, _hmtx.Start + (Math.Min(glyph, _advances - 1) * 4)) / (float)UnitsPerEm;

    /// <summary>Whether a glyph has ink. An emoji that the font has as a picture has none.</summary>
    internal bool HasInk(int glyph) => _compact is { } compact ? compact.HasInk(_data.Span, glyph) : Outline(_data.Span, glyph).Length > 0;

    /// <summary>Gives a glyph's outline to the pen.</summary>
    internal void Draw(int glyph, ref GlyphPen pen) {
        if (_compact is { } compact) {
            compact.Draw(_data.Span, glyph, ref pen);
        }
        else {
            int components = MaxComponents;
            Draw(_data.Span, glyph, ref pen, 0, ref components);
        }
        pen.Close();
    }

    private Table Outline(ReadOnlySpan<byte> file, int glyph) {
        if ((uint)glyph >= (uint)_glyphs)
            return default;
        long from, to;
        if (_longOffsets)
            (from, to) = (U32(file, _loca.Start + (glyph * 4)), U32(file, _loca.Start + (glyph * 4) + 4));
        else
            (from, to) = (U16(file, _loca.Start + (glyph * 2)) * 2, U16(file, _loca.Start + (glyph * 2) + 2) * 2);
        return to > from && to <= _glyf.Length ? new(_glyf.Start + (int)from, (int)(to - from)) : default;
    }

    private void Draw(ReadOnlySpan<byte> file, int glyph, ref GlyphPen pen, int depth, ref int components) {
        Table outline = Outline(file, glyph);
        if (outline.Length < 12)
            return;
        int contours = S16(file, outline.Start), at = outline.Start + 10;
        if (contours < 0) {
            Compose(file, at, ref pen, depth, ref components);
            return;
        }
        ReadOnlySpan<byte> glyf = file[..outline.End];
        int points = contours == 0 ? 0 : U16(glyf, at + ((contours - 1) * 2)) + 1;
        int flags = at + (contours * 2) + 2 + U16(glyf, at + (contours * 2));
        // The flags, the x and the y stand in three lists behind each other: the flags say how long each is.
        int xs = flags, wide = 0;
        for (int i = 0; i < points;) {
            byte flag = U8(glyf, xs++);
            int same = 1 + ((flag & 8) != 0 ? U8(glyf, xs++) : 0);
            wide += Math.Min(same, points - i) * ((flag & 2) != 0 ? 1 : (flag & 16) != 0 ? 0 : 2);
            i += same;
            if (xs > glyf.Length)
                return;
        }
        int ys = xs + wide, repeat = 0, x = 0, y = 0;
        byte now = 0;
        for (int contour = 0, point = 0; contour < contours; contour++) {
            int end = Math.Min(U16(glyf, at + (contour * 2)) + 1, points);
            Vector2 leading = default, control = default, first = default;
            bool started = false, pending = false, led = false;
            for (; point < end; point++) {
                if (repeat > 0) {
                    repeat--;
                }
                else {
                    now = U8(glyf, flags++);
                    if ((now & 8) != 0)
                        repeat = U8(glyf, flags++);
                }
                x += Delta(glyf, ref xs, (now & 2) != 0, (now & 16) != 0);
                y += Delta(glyf, ref ys, (now & 4) != 0, (now & 32) != 0);
                Vector2 to = new(x, y);
                bool on = (now & 1) != 0;
                if (!started) {
                    if (!on && !led) {
                        // It starts on a control point, which then closes it.
                        (leading, led) = (to, true);
                        continue;
                    }
                    first = on ? to : (leading + to) / 2;
                    pen.MoveTo(first);
                    started = true;
                    if (!on)
                        (control, pending) = (to, true);
                    continue;
                }
                if (pending)
                    pen.QuadraticTo(control, on ? to : (control + to) / 2);
                else if (on)
                    pen.LineTo(to);
                (control, pending) = (to, !on);
            }
            if (!started)
                continue;
            if (led) {
                if (pending)
                    pen.QuadraticTo(control, (control + leading) / 2);
                pen.QuadraticTo(leading, first);
            }
            else if (pending) {
                pen.QuadraticTo(control, first);
            }

            pen.Close();
        }
    }

    private static int Delta(ReadOnlySpan<byte> glyf, ref int at, bool isShort, bool same) {
        if (isShort)
            return same ? U8(glyf, at++) : -U8(glyf, at++);
        if (same)
            return 0;
        at += 2;
        return S16(glyf, at - 2);
    }

    /// <summary>A glyph made of others, such as a letter and its accent.</summary>
    private void Compose(ReadOnlySpan<byte> file, int at, ref GlyphPen pen, int depth, ref int components) {
        if (depth == MaxDepth)
            return;
        Placement outer = pen.Placement;
        int flags;
        do {
            if (components-- <= 0)
                break;
            flags = U16(file, at);
            int glyph = U16(file, at + 2);
            at += 4;
            Vector2 right = Vector2.UnitX, up = Vector2.UnitY, origin = default;
            bool words = (flags & 1) != 0;
            // Two numbers that are not a distance name points to lay on each other, which no font of today does.
            if ((flags & 2) != 0)
                origin = words ? new(S16(file, at), S16(file, at + 2)) : new((sbyte)U8(file, at), (sbyte)U8(file, at + 1));
            at += words ? 4 : 2;
            if ((flags & 8) != 0) {
                right.X = up.Y = Part(file, ref at);
            }
            else if ((flags & 0x40) != 0) {
                right.X = Part(file, ref at);
                up.Y = Part(file, ref at);
            }
            else if ((flags & 0x80) != 0) {
                right = new(Part(file, ref at), Part(file, ref at));
                up = new(Part(file, ref at), Part(file, ref at));
            }
            pen.Placement = new Placement(right, up, origin).Then(outer);
            Draw(file, glyph, ref pen, depth + 1, ref components);
        } while ((flags & 0x20) != 0);
        pen.Placement = outer;

        static float Part(ReadOnlySpan<byte> file, ref int at) {
            at += 2;
            return S16(file, at - 2) / 16384f;
        }
    }

    /// <summary>The table that says which glyph a Unicode character has: the whole of Unicode before its first plane.</summary>
    private static Table Characters(ReadOnlySpan<byte> file, Table cmap) {
        Table best = default;
        int rank = 0;
        for (int i = 0, count = U16(file, cmap.Start + 2); i < count; i++) {
            int entry = cmap.Start + 4 + (i * 8);
            if (entry + 8 > cmap.End)
                break;
            int platform = U16(file, entry), encoding = U16(file, entry + 2), start = Offset(cmap.Start + U32(file, entry + 4));
            if (platform is not 0 && !(platform is 3 && encoding is 1 or 10))
                continue;
            int format = U16(file, start), now = format switch { 12 => 2, 4 => 1, _ => 0 };
            if (now > rank && start < cmap.End)
                (best, rank) = (new(start, cmap.End - start), now);
        }
        return best;
    }

    private int Lookup(ReadOnlySpan<byte> file, int character) {
        int start = _cmap.Start;
        if (_cmapFormat == 12) {
            int low = 0, high = (int)Math.Min(U32(file, start + 12), (uint)_cmap.Length / 12) - 1;
            while (low <= high) {
                int middle = (low + high) >> 1, group = start + 16 + (middle * 12);
                uint first = U32(file, group);
                if ((uint)character < first)
                    high = middle - 1;
                else if ((uint)character > U32(file, group + 4))
                    low = middle + 1;
                else
                    return Known(U32(file, group + 8) + character - first);
            }
            return 0;
        }
        if (character > 0xFFFF)
            return 0;
        int segments = U16(file, start + 6) / 2, ends = start + 14, starts = ends + (segments * 2) + 2;
        int from = 0, to = segments - 1;
        while (from < to) {
            int middle = (from + to) >> 1;
            if (character > U16(file, ends + (middle * 2)))
                from = middle + 1;
            else
                to = middle;
        }
        int begin = U16(file, starts + (from * 2));
        if (segments == 0 || character < begin || character > U16(file, ends + (from * 2)))
            return 0;
        int delta = U16(file, starts + (segments * 2) + (from * 2)), slot = starts + (segments * 4) + (from * 2), range = U16(file, slot);
        if (range == 0)
            return Known((character + delta) & 0xFFFF);
        int glyph = U16(file, slot + range + ((character - begin) * 2));
        return glyph == 0 ? 0 : Known((glyph + delta) & 0xFFFF);
    }

    private int Known(long glyph) => glyph < _glyphs ? (int)glyph : 0;

    private static string ReadName(ReadOnlySpan<byte> file, Table name) {
        int count = U16(file, name.Start + 2), texts = name.Start + U16(file, name.Start + 4);
        string? found = null;
        int rank = 0;
        for (int i = 0; i < count; i++) {
            int entry = name.Start + 6 + (i * 12);
            if (entry + 12 > name.End)
                break;
            // The family as people know it before the one of four styles, and English before other languages.
            int id = U16(file, entry + 6), language = U16(file, entry + 4), now = id switch { 16 => 4, 1 => 2, _ => 0 };
            bool isUnicode = U16(file, entry) is 0 or 3, english = language is 0 or 0x409;
            if (now == 0 || (now += english ? 1 : 0) <= rank)
                continue;
            int at = texts + U16(file, entry + 10), length = U16(file, entry + 8);
            if (at + length > file.Length)
                continue;
            string text = Clean((isUnicode ? Encoding.BigEndianUnicode : Encoding.Latin1).GetString(file.Slice(at, length)));
            if (text.Length > 0)
                (found, rank) = (text, now);
        }
        return found ?? "";
    }

    /// <summary>Whether a table of names has the family, in any language, as one of all its styles or as one of four (Segoe UI, and Segoe UI Light).</summary>
    internal static bool HasFamily(ReadOnlySpan<byte> names, string family) {
        int count = U16(names, 2), texts = U16(names, 4);
        for (int i = 0; i < count; i++) {
            int entry = 6 + (i * 12), at = texts + U16(names, entry + 10), length = U16(names, entry + 8);
            if (U16(names, entry + 6) is 1 or 16 && length > 0 && at + length <= names.Length
                && family.Equals(Clean((U16(names, entry) is 0 or 3 ? Encoding.BigEndianUnicode : Encoding.Latin1).GetString(names.Slice(at, length))), StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
        }
        return false;
    }

    /// <summary>The name goes into the CSS of an SVG, so it keeps no character that means something there.</summary>
    internal static string Clean(string name) => string.Create(Count(name), name, static (output, name) => {
        int at = 0;
        foreach (char c in name) {
            if (IsPlain(c))
                output[at++] = c;
        }
    }).Trim();

    private static int Count(string name) {
        int count = 0;
        foreach (char c in name)
            count += IsPlain(c) ? 1 : 0;
        return count;
    }

    private static bool IsPlain(char c) => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.';

    private static Table Find(ReadOnlySpan<byte> file, int start, ReadOnlySpan<byte> tag) {
        for (int i = 0, count = U16(file, start + 4); i < count; i++) {
            int entry = start + 12 + (i * 16);
            if (!Is(file, entry, tag))
                continue;
            int at = Offset(U32(file, entry + 8));
            return at < file.Length ? new(at, (int)Math.Min(U32(file, entry + 12), (uint)(file.Length - at))) : default;
        }
        return default;
    }

    private static bool Is(ReadOnlySpan<byte> file, int at, ReadOnlySpan<byte> tag) =>
        (uint)at < (uint)file.Length && file[at..].StartsWith(tag);

    // An offset past what a span can have is one past the end of every file.
    private static int Offset(long value) => value is >= 0 and < int.MaxValue / 2 ? (int)value : int.MaxValue / 2;

    internal static byte U8(ReadOnlySpan<byte> file, int at) => (uint)at < (uint)file.Length ? file[at] : (byte)0;
    internal static int U16(ReadOnlySpan<byte> file, int at) => (uint)at < (uint)file.Length && file.Length - at >= 2 ? BinaryPrimitives.ReadUInt16BigEndian(file[at..]) : 0;
    internal static int S16(ReadOnlySpan<byte> file, int at) => (short)U16(file, at);
    internal static uint U32(ReadOnlySpan<byte> file, int at) => (uint)at < (uint)file.Length && file.Length - at >= 4 ? BinaryPrimitives.ReadUInt32BigEndian(file[at..]) : 0;
}
