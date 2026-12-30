using System.Text;
using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging.Buffers;

public sealed class Base64BufferWriterTests {
    public static TheoryData<int, int> Chunks() {
        var rows = new TheoryData<int, int>();
        foreach (int length in new[] { 0, 1, 2, 3, 7, 128, 4096, 65537 })
            foreach (int chunk in new[] { 1, 2, 5, 4096 })
                rows.Add(length, chunk);
        return rows;
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void ArbitraryBinaryChunkBoundaries_ProduceStandardPaddedBase64(int length, int chunk) {
        byte[] source = new byte[length];
        new Random(173).NextBytes(source);
        var output = new ByteBuffer();
        using var writer = new Base64BufferWriter(output);
        int index = 0;
        while (index < source.Length) {
            int count = Math.Min(chunk, source.Length - index);
            Span<byte> destination = index % 2 == 0 ? writer.GetSpan(count) : writer.GetMemory(count).Span;
            source.AsSpan(index, count).CopyTo(destination);
            writer.Advance(count);
            index += count;
        }
        writer.Advance(0);
        writer.Complete();
        Assert.Equal(Convert.ToBase64String(source), Encoding.UTF8.GetString(output.Span));
    }

    [Fact]
    public void Complete_SeparatesImagesAndDoesNotRepeatPadding() {
        var output = new ByteBuffer();
        using var writer = new Base64BufferWriter(output);
        foreach (byte value in new byte[] { 1, 2 }) {
            writer.GetSpan(1)[0] = value;
            writer.Advance(1);
            writer.Complete();
            writer.Complete();
        }
        Assert.Equal("AQ==Ag==", Encoding.UTF8.GetString(output.Span));
    }

    [Fact]
    public void InvalidBufferRequests_RejectWithoutWritingOutput() {
        var output = new ByteBuffer();
        using var writer = new Base64BufferWriter(output);
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.GetMemory(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Advance(-1));
        int length = writer.GetSpan(1).Length;
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.Advance(length + 1));
        Assert.True(output.Span.IsEmpty);
    }
}
