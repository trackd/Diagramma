using System.Buffers.Binary;
using System.Text;

namespace Diagramma.Tests.Text;

/// <summary>
/// Fonts made here, so that no font file needs a place and a license in the repository. Each letter is a block on the baseline, 0.8 em high: 'A' and 'x'
/// 0.5 em wide, 'B' the half of one (put together from it), '你' and '😀' 1 em wide. An em has 1000 units, 800 of them over the baseline.
/// </summary>
internal static class TestFont {
    internal static byte[] TrueType(string name = "Test Sans", bool mono = false, int block = 500, int weight = 400, bool italic = false, bool old = false) {
        byte[] a = Box(block, 800), wide = Box(1000, 800);
        // One component: glyph 1, moved by 0 and scaled by a half.
        byte[] half = [.. Shorts(-1, 0, 0, 250, 400, 0x0008 | 0x0002, 1), 0, 0, .. Shorts(0x2000)];
        byte[][] glyphs = [[], a, half, wide];
        var glyf = new List<byte>();
        var loca = new List<byte>();
        foreach (byte[] glyph in glyphs) {
            loca.AddRange(Int(glyf.Count));
            glyf.AddRange(glyph);
        }
        loca.AddRange(Int(glyf.Count));
        (string Name, byte[] Data)[] common = Common(name, mono);
        if (old) {
            // The style in the header, as before there was an OS/2 table.
            BinaryPrimitives.WriteUInt16BigEndian(common[0].Data.AsSpan(44), (ushort)((weight >= 600 ? 1 : 0) | (italic ? 2 : 0)));
            return File(0x00010000, [.. common, ("glyf", [.. glyf]), ("loca", [.. loca])]);
        }
        return File(0x00010000, [.. common, ("OS/2", [.. Shorts(4, 0, weight, 5), .. new byte[54], .. Shorts(italic ? 1 : 0), .. new byte[32]]), ("glyf", [.. glyf]), ("loca", [.. loca])]);
    }

    /// <summary>The same letters with the curves of the CFF format, in one part or, as in a font for Chinese, in parts.</summary>
    internal static byte[] Compact(string name = "Test Compact", bool parts = false) {
        byte[] header = [1, 0, 4, 1], names = Index("T"u8.ToArray()), none = [0, 0];
        byte[] glyphs = Index([14], Charstring(500, 800), Charstring(250, 400), Charstring(1000, 800));
        // Every number takes five bytes, so the length of the dictionary doesn't hang on what it says.
        byte[] Top(int at, int array, int select) {
            return parts
            ? [.. Number(at), 17, .. Number(array), 12, 36, .. Number(select), 12, 37] : [.. Number(at), 17];
        }

        int start = header.Length + names.Length + Index(Top(0, 0, 0)).Length + none.Length + none.Length;
        byte[] part = Index([.. Number(0), .. Number(0), 18]);
        byte[] table = [.. header, .. names, .. Index(Top(start, start + glyphs.Length, start + glyphs.Length + part.Length)), .. none, .. none, .. glyphs];
        if (parts)
            table = [.. table, .. part, 0, 0, 0, 0, 0];
        return File(0x4F54544F, [.. Common(name, false), ("CFF ", table)]);
    }

    internal static byte[] Collection(params byte[][] fonts) {
        // The tables of a font say where they are from the start of the file, so each is moved.
        var file = new List<byte>([.. "ttcf"u8, .. Int(0x00010000), .. Int(fonts.Length)]);
        int at = file.Count + (fonts.Length * 4);
        foreach (byte[] font in fonts) {
            file.AddRange(Int(at));
            at += font.Length;
        }
        at = file.Count;
        foreach (byte[] font in fonts) {
            byte[] moved = [.. font];
            for (int i = 0, tables = BinaryPrimitives.ReadUInt16BigEndian(moved.AsSpan(4)); i < tables; i++) {
                Span<byte> offset = moved.AsSpan(12 + (i * 16) + 8);
                BinaryPrimitives.WriteInt32BigEndian(offset, BinaryPrimitives.ReadInt32BigEndian(offset) + at);
            }
            file.AddRange(moved);
            at += moved.Length;
        }
        return [.. file];
    }

    private static (string Name, byte[] Data)[] Common(string name, bool mono) {
        byte[] head = new byte[54], hhea = new byte[36], post = new byte[32], text = Encoding.BigEndianUnicode.GetBytes(name);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(18), 1000);
        BinaryPrimitives.WriteUInt16BigEndian(head.AsSpan(50), 1);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(4), 800);
        BinaryPrimitives.WriteInt16BigEndian(hhea.AsSpan(6), -200);
        BinaryPrimitives.WriteUInt16BigEndian(hhea.AsSpan(34), 4);
        post[15] = mono ? (byte)1 : (byte)0;
        (int From, int Glyph)[] characters = [('A', 1), ('B', 2), ('x', 1), (0x4F60, 3), (0xFFFF, 0)];
        int count = characters.Length;
        byte[] segments = [.. Shorts(4, 16 + (count * 8), 0, count * 2, 0, 0, 0), .. characters.SelectMany(static c => Shorts(c.From)), 0, 0,
            .. characters.SelectMany(static c => Shorts(c.From)), .. characters.SelectMany(static c => Shorts(c.Glyph - c.From)), .. new byte[count * 2]];
        (int From, int Glyph)[] groups = characters[..^1].Append((From: 0x1F600, Glyph: 3)).ToArray();
        byte[] all = [.. Shorts(12, 0), .. Int(16 + (groups.Length * 12)), .. Int(0), .. Int(groups.Length),
            .. groups.SelectMany(static g => (byte[])[.. Int(g.From), .. Int(g.From), .. Int(g.Glyph)])];
        return [
            ("head", head), ("hhea", hhea), ("maxp", [.. Int(0x00010000), .. Shorts(4)]), ("post", post),
            ("hmtx", Shorts(500, 0, 500, 0, 500, 0, 1000, 0)),
            ("name", [.. Shorts(0, 1, 18, 3, 1, 0x409, 1, text.Length, 0), .. text]),
            // The larger table only where the font is not monospace, so that both kinds are read.
            ("cmap", [.. Shorts(0, 1, 3, mono ? 1 : 10), .. Int(12), .. mono ? segments : all]),
        ];
    }

    private static byte[] File(int kind, (string Name, byte[] Data)[] tables) {
        List<byte> file = [.. Int(kind), .. Shorts(tables.Length, 0, 0, 0)], data = [];
        int start = file.Count + (tables.Length * 16);
        foreach ((string name, byte[] table) in tables) {
            file.AddRange([.. Encoding.ASCII.GetBytes(name), .. Int(0), .. Int(start + data.Count), .. Int(table.Length)]);
            data.AddRange(table);
            while (data.Count % 4 != 0)
                data.Add(0);
        }
        return [.. file, .. data];
    }

    // A square of four points on the line: all steps as two bytes.
    private static byte[] Box(int width, int height) =>
        [.. Shorts(1, 0, 0, width, height, 3, 0), 1, 1, 1, 1, .. Shorts(0, 0, width, 0, 0, height, 0, -height)];

    private static byte[] Charstring(int width, int height) =>
        [.. Short(0), .. Short(0), 21, .. Short(height), 7, .. Short(width), 6, .. Short(-height), 7, 14];

    private static byte[] Index(params byte[][] items) {
        List<byte> index = [.. Shorts(items.Length), 4];
        int at = 1;
        foreach (byte[] item in (byte[][])[.. items, []]) {
            index.AddRange(Int(at));
            at += item.Length;
        }
        return [.. index, .. items.SelectMany(static item => item)];
    }

    private static byte[] Number(int value) => [29, .. Int(value)];
    private static byte[] Short(int value) => [28, .. Shorts(value)];
    private static byte[] Shorts(params int[] values) => [.. values.SelectMany(static value => (byte[])[(byte)(value >> 8), (byte)value])];
    private static byte[] Int(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}
