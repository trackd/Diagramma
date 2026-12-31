using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Diagramma.Tests.Imaging;

/// <summary>Test-only PNG checker: chunk walk, independent bitwise CRC, IHDR fields, inflate and unfilter.</summary>
internal sealed class PngReader {
    public List<string> ChunkOrder { get; } = [];
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int BitDepth { get; private set; }
    public int ColorType { get; private set; }
    public byte[] Palette { get; private set; } = [];
    public byte[]? Transparency { get; private set; }
    public int IdatChunks { get; private set; }
    /// <summary>Unfiltered scanlines without filter bytes.</summary>
    public byte[] Pixels { get; private set; } = [];
    /// <summary>The filter type byte of each scanline.</summary>
    public byte[] Filters { get; private set; } = [];

    public static PngReader Read(ReadOnlySpan<byte> png) {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        Assert.True(png[..8].SequenceEqual(signature), "PNG signature");
        var reader = new PngReader();
        using var idat = new MemoryStream();
        int offset = 8;
        while (offset < png.Length) {
            int length = BinaryPrimitives.ReadInt32BigEndian(png[offset..]);
            string type = Encoding.ASCII.GetString(png.Slice(offset + 4, 4));
            ReadOnlySpan<byte> data = png.Slice(offset + 8, length);
            uint crc = BinaryPrimitives.ReadUInt32BigEndian(png[(offset + 8 + length)..]);
            Assert.Equal(BitwiseCrc(png.Slice(offset + 4, length + 4)), crc);
            reader.ChunkOrder.Add(type);
            switch (type) {
                case "IHDR":
                    Assert.Equal(13, length);
                    reader.Width = BinaryPrimitives.ReadInt32BigEndian(data);
                    reader.Height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                    reader.BitDepth = data[8];
                    reader.ColorType = data[9];
                    Assert.Equal(0, data[10]);
                    Assert.Equal(0, data[11]);
                    Assert.Equal(0, data[12]);
                    break;
                case "PLTE":
                    reader.Palette = data.ToArray();
                    break;
                case "tRNS":
                    reader.Transparency = data.ToArray();
                    break;
                case "IDAT":
                    reader.IdatChunks++;
                    idat.Write(data);
                    break;
                case "IEND":
                    Assert.Equal(0, length);
                    break;
            }
            offset += length + 12;
        }
        Assert.Equal(png.Length, offset);
        int bytesPerPixel = reader.ColorType switch { 6 => 4, 2 => 3, _ => 1 };
        int stride = reader.Width * bytesPerPixel;
        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        zlib.CopyTo(raw);
        byte[] filtered = raw.ToArray();
        Assert.Equal(reader.Height * (stride + 1), filtered.Length);
        byte[] pixels = new byte[reader.Height * stride];
        reader.Filters = new byte[reader.Height];
        for (int y = 0; y < reader.Height; y++) {
            byte filter = filtered[y * (stride + 1)];
            reader.Filters[y] = filter;
            for (int x = 0; x < stride; x++) {
                int value = filtered[(y * (stride + 1)) + 1 + x];
                int left = x >= bytesPerPixel ? pixels[(y * stride) + x - bytesPerPixel] : 0;
                int up = y > 0 ? pixels[((y - 1) * stride) + x] : 0;
                int corner = x >= bytesPerPixel && y > 0 ? pixels[((y - 1) * stride) + x - bytesPerPixel] : 0;
                value += filter switch {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, corner),
                    _ => throw new InvalidDataException("filter"),
                };
                pixels[(y * stride) + x] = (byte)value;
            }
        }
        // Colors without an alpha are opaque pixels.
        if (reader.ColorType == 2) {
            byte[] opaque = new byte[reader.Width * reader.Height * 4];
            for (int i = 0; i < opaque.Length; i++)
                opaque[i] = i % 4 == 3 ? (byte)255 : pixels[(i / 4 * 3) + (i % 4)];
            pixels = opaque;
        }
        reader.Pixels = pixels;
        return reader;
    }

    private static int Paeth(int a, int b, int c) {
        int p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static uint BitwiseCrc(ReadOnlySpan<byte> data) {
        uint crc = 0xFFFFFFFF;
        foreach (byte value in data) {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ (0xEDB88320u & (uint)-(int)(crc & 1));
        }
        return ~crc;
    }
}
