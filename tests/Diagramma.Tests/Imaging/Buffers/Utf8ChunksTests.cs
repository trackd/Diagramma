using System.Text;

namespace Diagramma.Tests.Imaging.Buffers;

public sealed class Utf8ChunksTests {
    public static TheoryData<int, int, bool> Writes() {
        var rows = new TheoryData<int, int, bool>();
        foreach (int length in new[] { 0, 1, 5, 65535, 65536, 65537, 200_003 }) {
            foreach (int piece in new[] { 1, 3, 7, 4096, 70_000 }) {
                foreach (bool invalid in new[] { false, true })
                    rows.Add(length, piece, invalid);
            }
        }

        return rows;
    }

    [Theory]
    [MemberData(nameof(Writes))]
    public void AnyPiecesAcrossChunks_DecodeAsTheWholeSpanDoes(int length, int piece, bool invalid) {
        byte[] source = Source(length, invalid);
        using var chunks = new Utf8Chunks();
        int index = 0;
        while (index < source.Length) {
            int count = Math.Min(piece, source.Length - index);
            Span<byte> destination = index % 2 == 0 ? chunks.GetSpan(count) : chunks.GetMemory(count).Span;
            source.AsSpan(index, count).CopyTo(destination);
            chunks.Advance(count);
            index += count;
        }
        Assert.Equal(Encoding.UTF8.GetString(source), chunks.ToString());
    }

    [Fact]
    public void AdvancePastTheSpan_Throws() {
        using var chunks = new Utf8Chunks();
        int length = chunks.GetSpan(1).Length;
        Assert.Throws<InvalidOperationException>(() => chunks.Advance(length + 1));
    }

    /// <summary>ASCII with two-, three- and four-byte characters, and with <paramref name="invalid"/> stray and cut sequences.</summary>
    private static byte[] Source(int length, bool invalid) {
        var random = new Random(4111);
        string[] pieces = ["a", "<g>", "\u00e9", "\u20ac", "\U0001F600", "\n"];
        byte[][] broken = [[0x80], [0xE2, 0x82], [0xF0, 0x9F], [0xC3], [0xFF]];
        var bytes = new List<byte>(length + 8);
        while (bytes.Count < length) {
            if (invalid && random.Next(8) == 0)
                bytes.AddRange(broken[random.Next(broken.Length)]);
            else
                bytes.AddRange(Encoding.UTF8.GetBytes(pieces[random.Next(pieces.Length)]));
        }
        return bytes.GetRange(0, length).ToArray();
    }
}
