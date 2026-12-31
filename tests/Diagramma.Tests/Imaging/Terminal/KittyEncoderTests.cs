using System.IO.Compression;
using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging.Terminal;

[Collection(SerialImaging.Name)]
public sealed class KittyEncoderTests {
    private const string Esc = "\u001b";

    [Fact]
    public void SingleChunk_HasNoMoreKeyAndQuietMode() {
        byte[] rgba = [255, 0, 0, 255, 0, 0, 255, 128];
        string command = Encode(rgba, 2, 1, default);
        Assert.Equal($"{Esc}_Ga=T,f=32,s=2,v=1,q=2;{Convert.ToBase64String(rgba)}{Esc}\\", command);
    }

    [Fact]
    public void AllKeys_AreWrittenInOrder() {
        byte[] rgba = new byte[4];
        string command = Encode(rgba, 1, 1, new KittyOptions {
            ImageId = 7,
            PlacementId = 3,
            Columns = 20,
            Rows = 5,
            ZIndex = -1,
            KeepCursor = true,
            Responses = true,
        });
        Assert.StartsWith($"{Esc}_Ga=T,f=32,s=1,v=1,i=7,p=3,c=20,r=5,z=-1,C=1;", command);
        Assert.DoesNotContain("q=", command);
    }

    [Theory]
    [InlineData(768, 1)]   // 3072 bytes: exactly one full 4096-character chunk
    [InlineData(769, 2)]
    [InlineData(1536, 2)]  // exactly two full chunks
    [InlineData(2000, 3)]
    public void Chunks_SplitAtTheProtocolMaximum(int pixels, int expectedChunks) {
        byte[] rgba = new byte[pixels * 4];
        Random.Shared.NextBytes(rgba);
        string command = Encode(rgba, pixels, 1, new KittyOptions { ImageId = 1 });
        List<(string Control, string Payload)> chunks = Split(command);
        Assert.Equal(expectedChunks, chunks.Count);
        for (int i = 0; i < chunks.Count; i++) {
            bool last = i == chunks.Count - 1;
            Assert.True(chunks[i].Payload.Length <= KittyEncoder.ChunkSize);
            if (!last)
                Assert.Equal(KittyEncoder.ChunkSize, chunks[i].Payload.Length);
            if (i == 0)
                Assert.Equal(expectedChunks > 1, chunks[i].Control.EndsWith(",m=1", StringComparison.Ordinal));
            else
                Assert.Equal(last ? "m=0,q=2" : "m=1,q=2", chunks[i].Control);
        }
        Assert.Equal(rgba, Convert.FromBase64String(string.Concat(chunks.Select(chunk => chunk.Payload))));
    }

    [Fact]
    public void RgbFormat_DropsAlpha() {
        byte[] rgba = new byte[1000 * 4];
        Random.Shared.NextBytes(rgba);
        string command = Encode(rgba, 1000, 1, new KittyOptions { Format = KittyFormat.Rgb });
        List<(string Control, string Payload)> chunks = Split(command);
        Assert.Contains("f=24", chunks[0].Control);
        byte[] rgb = Convert.FromBase64String(string.Concat(chunks.Select(chunk => chunk.Payload)));
        Assert.Equal(3000, rgb.Length);
        for (int i = 0; i < 1000; i++)
            Assert.Equal(rgba.AsSpan(i * 4, 3).ToArray(), rgb.AsSpan(i * 3, 3).ToArray());
    }

    [Fact]
    public void Compressed_InflatesToThePixels() {
        var raster = new RgbaRaster();
        ImagingSamples.Parse(ImagingSamples.Flowchart).Rasterize(raster);
        string command = KittyEncoder.Encode(raster, new KittyOptions { Compress = true });
        List<(string Control, string Payload)> chunks = Split(command);
        Assert.Contains(",o=z", chunks[0].Control);
        byte[] compressed = Convert.FromBase64String(string.Concat(chunks.Select(chunk => chunk.Payload)));
        using var zlib = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var inflated = new MemoryStream();
        zlib.CopyTo(inflated);
        Assert.True(raster.Pixels.Span.SequenceEqual(inflated.ToArray()));
    }

    [Fact]
    public void Transmit_StoresWithoutPlacementKeys() {
        byte[] rgba = new byte[1000 * 4];
        Random.Shared.NextBytes(rgba);
        using var writer = new TextBufferWriter(256);
        KittyEncoder.Transmit(writer, rgba, 1000, 1, new KittyOptions { ImageId = 5, PlacementId = 2, Columns = 9, ZIndex = -1, KeepCursor = true });
        List<(string Control, string Payload)> chunks = Split(writer.ToString());
        Assert.Equal("a=t,f=32,s=1000,v=1,i=5,q=2,m=1", chunks[0].Control);
        Assert.Equal(rgba, Convert.FromBase64String(string.Concat(chunks.Select(chunk => chunk.Payload))));
        Assert.Throws<ArgumentOutOfRangeException>(() => KittyEncoder.Transmit(writer, rgba, 1000, 1, default));
    }

    [Fact]
    public void Place_ShowsAStoredImage() {
        Assert.Equal($"{Esc}_Ga=p,i=5,p=2,c=40,r=10,z=-1,C=1,q=2{Esc}\\",
            KittyEncoder.Place(new KittyOptions { ImageId = 5, PlacementId = 2, Columns = 40, Rows = 10, ZIndex = -1, KeepCursor = true, Compress = true }));
        Assert.Equal($"{Esc}_Ga=p,i=5{Esc}\\", KittyEncoder.Place(new KittyOptions { ImageId = 5, Responses = true }));
        Assert.Throws<ArgumentOutOfRangeException>(() => KittyEncoder.Place(default));
    }

    [Fact]
    public void Delete_ById() {
        Assert.Equal($"{Esc}_Ga=d,d=I,i=7,q=2{Esc}\\", KittyEncoder.Delete(7));
        Assert.Equal($"{Esc}_Ga=d,d=i,i=7,p=2{Esc}\\", KittyEncoder.Delete(7, 2, KittyDeleteOptions.None));
        Assert.Equal($"{Esc}_Ga=d,d=i,i=7,q=2{Esc}\\", KittyEncoder.Delete(7, options: KittyDeleteOptions.Quiet));
        Assert.Throws<ArgumentOutOfRangeException>(() => KittyEncoder.Delete(0));
    }

    private static string Encode(byte[] rgba, int width, int height, KittyOptions options) {
        using var writer = new TextBufferWriter(256);
        KittyEncoder.Write(writer, rgba, width, height, options);
        return writer.ToString();
    }

    private static List<(string Control, string Payload)> Split(string command) {
        var chunks = new List<(string, string)>();
        int index = 0;
        while (index < command.Length) {
            Assert.Equal($"{Esc}_G", command.Substring(index, 3));
            int end = command.IndexOf($"{Esc}\\", index, StringComparison.Ordinal);
            string body = command[(index + 3)..end];
            int semicolon = body.IndexOf(';', StringComparison.Ordinal);
            chunks.Add((body[..semicolon], body[(semicolon + 1)..]));
            index = end + 2;
        }
        return chunks;
    }
}
