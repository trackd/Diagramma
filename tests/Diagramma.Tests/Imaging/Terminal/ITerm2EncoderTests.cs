using System.Text;
using Diagramma.Imaging;

namespace Diagramma.Tests.Imaging.Terminal;

[Collection(SerialImaging.Name)]
public sealed class ITerm2EncoderTests {
    [Fact]
    public void Frames_PngWithSizeAndCells() {
        byte[] png = PngEncoder.Encode(ImagingSamples.Parse(ImagingSamples.Flowchart).Rasterize(4, 8));
        string sequence = ITerm2Encoder.Encode(png, new ITerm2Options { Width = ITerm2Size.Cells(40) });
        string prefix = $"\u001b]1337;File=inline=1;size={png.Length};width=40;height=auto;preserveAspectRatio=1:";
        Assert.StartsWith(prefix, sequence);
        Assert.EndsWith("\u001b\\", sequence);
        Assert.Equal(png, Convert.FromBase64String(sequence[prefix.Length..^2]));
    }

    [Fact]
    public void LargePayload_IsOneContinuousBase64String() {
        byte[] png = new byte[10_000];
        Random.Shared.NextBytes(png);
        string sequence = ITerm2Encoder.Encode(png, new ITerm2Options { Width = ITerm2Size.Pixels(300), Height = ITerm2Size.Percent(50), Stretch = true });
        int colon = sequence.IndexOf(':', StringComparison.Ordinal);
        Assert.Equal("\u001b]1337;File=inline=1;size=10000;width=300px;height=50%;preserveAspectRatio=0", sequence[..colon]);
        Assert.Equal(Convert.ToBase64String(png), sequence[(colon + 1)..^2]);
    }

    [Theory]
    [InlineData(10_000, 4096, 4)]
    [InlineData(3072, 4096, 1)]  // exactly one full part
    [InlineData(100, 6, 34)]     // 6 rounds down to 4 characters (3 bytes) per part
    public void Multipart_SplitsIntoFileParts(int length, int partLength, int expectedParts) {
        byte[] png = new byte[length];
        Random.Shared.NextBytes(png);
        string sequence = ITerm2Encoder.Encode(png, new ITerm2Options { PartLength = partLength });
        string[] commands = sequence.Split("\u001b\\", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal($"\u001b]1337;MultipartFile=inline=1;size={length};width=auto;height=auto;preserveAspectRatio=1", commands[0]);
        Assert.Equal("\u001b]1337;FileEnd", commands[^1]);
        string[] parts = commands[1..^1];
        Assert.Equal(expectedParts, parts.Length);
        var payload = new StringBuilder();
        foreach (string part in parts) {
            Assert.StartsWith("\u001b]1337;FilePart=", part);
            string base64 = part["\u001b]1337;FilePart=".Length..];
            Assert.True(base64.Length <= Math.Max(4, partLength / 4 * 4));
            payload.Append(base64);
        }
        Assert.Equal(png, Convert.FromBase64String(payload.ToString()));
    }

    [Fact]
    public void Sizes_AreValidated() {
        Assert.Throws<ArgumentOutOfRangeException>(() => ITerm2Encoder.Encode([1], new ITerm2Options { Width = ITerm2Size.Cells(0) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ITerm2Encoder.Encode([1], new ITerm2Options { Height = ITerm2Size.Pixels(-1) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ITerm2Encoder.Encode([1], new ITerm2Options { PartLength = -1 }));
    }

    [Fact]
    public void Renderer_UsesSceneCellsByDefault() {
        TextScene scene = ImagingSamples.Parse(ImagingSamples.Flowchart);
        string sequence = new ImageRenderer().RenderTerminal(scene, new ImageOptions { Protocol = ImageProtocol.ITerm2 });
        Assert.Contains($";width={scene.Width};height={scene.Height};", sequence);
    }
}
