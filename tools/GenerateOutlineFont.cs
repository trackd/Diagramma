#:property TreatWarningsAsErrors=false
#:property CodeAnalysisTreatWarningsAsErrors=false
#:property PublishAot=false
// Writes src/Diagramma/Rendering/Painting/OutlineFont.bin, the glyph outlines OutlineFont draws, from two TrueType fonts:
//   dotnet run tools/GenerateOutlineFont.cs -- <LiberationSans-Regular.ttf> <LiberationMono-Regular.ttf> <output>
// Format (little endian): per face u16 count, u32 length of the glyph data, then count entries sorted by code
// (u16 code, u16 advance in 1/1000 em, u32 offset into the data), then the data. A glyph is a varint contour count;
// a contour is a varint point count, then per point zigzag(dx) << 1 | onCurve and zigzag(dy), in 1/2048 em, y up.
using System.Buffers.Binary;
using System.Text;

(int From, int To)[] ranges = [
    (0x20, 0x7E), (0xA0, 0x17F), (0x218, 0x21B), (0x2C6, 0x2DD), (0x370, 0x45F), (0x490, 0x491), (0x1E80, 0x1E85),
    (0x2010, 0x2027), (0x2030, 0x2044), (0x20AC, 0x20AC), (0x2116, 0x2122), (0x2190, 0x2195), (0x2200, 0x2265),
];
using var output = new MemoryStream();
byte[] buffer = new byte[8];
foreach (string path in args[..2]) {
    var font = new TrueType(File.ReadAllBytes(path));
    foreach (int id in (int[])[0, 5, 7, 13])
        Console.WriteLine(font.Name(id));
    var entries = new MemoryStream();
    var data = new MemoryStream();
    int count = 0;
    foreach ((int from, int to) in ranges) {
        for (int code = from; code <= to; code++) {
            int glyph = font.Glyph(code);
            if (glyph == 0)
                continue;
            BinaryPrimitives.WriteUInt16LittleEndian(buffer, (ushort)code);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(2), (ushort)Math.Round(font.Advance(glyph) * 1000.0 / 2048));
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(4), (uint)data.Length);
            entries.Write(buffer);
            count++;
            var contours = font.Outline(glyph);
            Varint(data, contours.Count);
            int x = 0, y = 0;
            foreach (var contour in contours) {
                Varint(data, contour.Count);
                foreach (var point in contour) {
                    Varint(data, (Zigzag(point.X - x) << 1) | (point.On ? 1 : 0));
                    Varint(data, Zigzag(point.Y - y));
                    (x, y) = (point.X, point.Y);
                }
            }
        }
    }
    BinaryPrimitives.WriteUInt16LittleEndian(buffer, (ushort)count);
    BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(2), (uint)data.Length);
    output.Write(buffer.AsSpan(0, 6));
    entries.WriteTo(output);
    data.WriteTo(output);
    Console.WriteLine($"{count} glyphs, {data.Length} bytes");
}
File.WriteAllBytes(args[2], output.ToArray());

static int Zigzag(int value) => (value << 1) ^ (value >> 31);

static void Varint(MemoryStream stream, int value) {
    for (; value >= 0x80; value >>>= 7)
        stream.WriteByte((byte)(value | 0x80));
    stream.WriteByte((byte)value);
}

internal sealed class TrueType {
    private readonly byte[] _file;
    private readonly Dictionary<string, int> _tables = [];
    private readonly int _cmap;

    internal TrueType(byte[] file) {
        _file = file;
        for (int i = 0; i < U16(4); i++)
            _tables[Encoding.ASCII.GetString(file, 12 + (i * 16), 4)] = (int)U32(12 + (i * 16) + 8);
        if (U16(_tables["head"] + 18) != 2048)
            throw new InvalidDataException("Expected 2048 units per em.");
        int cmap = _tables["cmap"];
        for (int i = 0; i < U16(cmap + 2); i++) {
            int record = cmap + 4 + (i * 8), table = cmap + (int)U32(record + 4);
            if (U16(record) == 3 && U16(record + 2) == 1 && U16(table) == 4)
                _cmap = table;
        }
        if (_cmap == 0)
            throw new InvalidDataException("No Unicode BMP cmap.");
    }

    private ushort U16(int at) => BinaryPrimitives.ReadUInt16BigEndian(_file.AsSpan(at));
    private short S16(int at) => BinaryPrimitives.ReadInt16BigEndian(_file.AsSpan(at));
    private uint U32(int at) => BinaryPrimitives.ReadUInt32BigEndian(_file.AsSpan(at));

    internal string Name(int id) {
        int name = _tables["name"], strings = name + U16(name + 4);
        for (int i = 0; i < U16(name + 2); i++) {
            int record = name + 6 + (i * 12);
            if (U16(record) == 3 && U16(record + 6) == id)
                return Encoding.BigEndianUnicode.GetString(_file, strings + U16(record + 10), U16(record + 8));
        }
        return "";
    }

    internal int Glyph(int code) {
        int segments = U16(_cmap + 6) / 2, ends = _cmap + 14, starts = ends + (segments * 2) + 2, deltas = starts + (segments * 2), offsets = deltas + (segments * 2);
        for (int i = 0; i < segments; i++) {
            if (code > U16(ends + (i * 2)))
                continue;
            int start = U16(starts + (i * 2));
            if (code < start)
                return 0;
            int offset = U16(offsets + (i * 2));
            int glyph = offset == 0 ? code : U16(offsets + (i * 2) + offset + ((code - start) * 2));
            return offset != 0 && glyph == 0 ? 0 : (glyph + U16(deltas + (i * 2))) & 0xFFFF;
        }
        return 0;
    }

    internal int Advance(int glyph) => U16(_tables["hmtx"] + (Math.Min(glyph, U16(_tables["hhea"] + 34) - 1) * 4));

    internal List<List<(int X, int Y, bool On)>> Outline(int glyph) {
        int loca = _tables["loca"];
        bool wide = U16(_tables["head"] + 50) != 0;
        int start = wide ? (int)U32(loca + (glyph * 4)) : U16(loca + (glyph * 2)) * 2;
        int end = wide ? (int)U32(loca + (glyph * 4) + 4) : U16(loca + (glyph * 2) + 2) * 2;
        List<List<(int X, int Y, bool On)>> result = [];
        if (start == end)
            return result;
        int at = _tables["glyf"] + start, contours = S16(at);
        at += 10;
        if (contours < 0) {
            int flags;
            do {
                flags = U16(at);
                int child = U16(at + 2), dx, dy;
                at += 4;
                if ((flags & 2) == 0)
                    throw new InvalidDataException("Point-matched composite.");
                if ((flags & 1) != 0) {
                    (dx, dy) = (S16(at), S16(at + 2));
                    at += 4;
                }
                else {
                    (dx, dy) = ((sbyte)_file[at], (sbyte)_file[at + 1]);
                    at += 2;
                }
                double a = 1, b = 0, c = 0, d = 1;
                if ((flags & 8) != 0) {
                    a = d = S16(at) / 16384.0;
                    at += 2;
                }
                else if ((flags & 0x40) != 0) {
                    (a, d) = (S16(at) / 16384.0, S16(at + 2) / 16384.0);
                    at += 4;
                }
                else if ((flags & 0x80) != 0) {
                    (a, b, c, d) = (S16(at) / 16384.0, S16(at + 2) / 16384.0, S16(at + 4) / 16384.0, S16(at + 6) / 16384.0);
                    at += 8;
                }
                foreach (var contour in Outline(child)) {
                    List<(int X, int Y, bool On)> moved = [];
                    foreach (var p in contour)
                        moved.Add(((int)Math.Round((p.X * a) + (p.Y * c)) + dx, (int)Math.Round((p.X * b) + (p.Y * d)) + dy, p.On));
                    // A mirrored component would cancel instead of add where it overlaps.
                    if ((a * d) - (b * c) < 0)
                        moved.Reverse();
                    result.Add(moved);
                }
            }
            while ((flags & 0x20) != 0);
            return result;
        }
        int[] ends = new int[contours];
        for (int i = 0; i < contours; i++, at += 2)
            ends[i] = U16(at);
        at += 2 + U16(at);
        int count = contours == 0 ? 0 : ends[^1] + 1;
        byte[] flag = new byte[count];
        for (int i = 0; i < count;) {
            byte value = _file[at++];
            flag[i++] = value;
            if ((value & 8) != 0) {
                for (int repeat = _file[at++]; repeat > 0; repeat--)
                    flag[i++] = value;
            }
        }
        int[] xs = Coordinates(2, 16), ys = Coordinates(4, 32);
        for (int i = 0, first = 0; i < contours; first = ends[i++] + 1) {
            List<(int X, int Y, bool On)> contour = [];
            for (int p = first; p <= ends[i]; p++)
                contour.Add((xs[p], ys[p], (flag[p] & 1) != 0));
            result.Add(contour);
        }
        return result;

        int[] Coordinates(int shortBit, int sameBit) {
            int[] values = new int[count];
            int value = 0;
            for (int i = 0; i < count; i++) {
                if ((flag[i] & shortBit) != 0) {
                    value += (flag[i] & sameBit) != 0 ? _file[at++] : -_file[at++];
                }
                else if ((flag[i] & sameBit) == 0) {
                    value += S16(at);
                    at += 2;
                }
                values[i] = value;
            }
            return values;
        }
    }
}
