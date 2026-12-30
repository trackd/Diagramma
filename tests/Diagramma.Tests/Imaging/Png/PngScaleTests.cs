using System.Buffers;
using System.Buffers.Binary;
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Rendering;

namespace Diagramma.Tests.Imaging.Png;

/// <summary>The scale of a PNG: every call takes it, it has one range, and the limits hold for the picture at that scale.</summary>
public sealed class PngScaleTests {
    private const string Source = "flowchart LR\nA[Cart] --> B[Order]";

    private static readonly Dictionary<string, Func<float, PixelLayoutOptions?, byte[]>> s_calls = new(StringComparer.Ordinal) {
        ["ToPng"] = static (scale, layout) => MermaidDiagram.ToPng(Source, scale: scale, layout: layout),
        ["WritePng"] = static (scale, layout) => Written(output => MermaidDiagram.WritePng(Source, output, scale: scale, layout: layout)),
        ["builder ToPng"] = static (scale, layout) => Built().ToPng(scale: scale, layout: layout),
        ["builder WritePng"] = static (scale, layout) => Written(output => Built().WritePng(output, scale: scale, layout: layout)),
        ["comparison"] = static (scale, layout) => MermaidDiagram.Compare("flowchart LR\nA[Cart]", Source).ToPng(scale: scale, layout: layout),
    };

    public static TheoryData<string> Calls => [.. s_calls.Keys];

    [Theory]
    [MemberData(nameof(Calls))]
    public void APicture_IsLargerByItsScale(string call) {
        Func<float, PixelLayoutOptions?, byte[]> draw = s_calls[call];
        (int width, int height) = Size(draw(1, null));
        foreach (float scale in (float[])[0.5f, 1.5f, 2, 8]) {
            (int wide, int high) = Size(draw(scale, null));
            // The size at scale 1 is rounded up to a whole pixel.
            Assert.InRange(wide, ((width - 1) * scale) - 1, (width * scale) + 1);
            Assert.InRange(high, ((height - 1) * scale) - 1, (height * scale) + 1);
        }
    }

    [Theory]
    [MemberData(nameof(Calls))]
    public void AScaleOutOfItsRange_IsRefusedAtOnce(string call) {
        foreach (float scale in (float[])[0, -1, 8.01f, float.NaN, float.PositiveInfinity, float.NegativeInfinity]) {
            var refusal = Assert.Throws<ArgumentOutOfRangeException>("scale", () => s_calls[call](scale, null));
            Assert.StartsWith("The scale is a number above 0 and at most 8.", refusal.Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(Calls))]
    public void TheLimitOnPixels_HoldsForTheScaledPicture(string call) {
        (int width, int height) = Size(s_calls[call](1, null));
        var layout = new PixelLayoutOptions { Security = new SecurityProfile { MaxRasterPixels = (long)width * height * 2 } };
        Assert.Equal((width, height), Size(s_calls[call](1, layout)));
        Assert.Equal("LIMIT", Assert.Throws<MermaidException>(() => s_calls[call](2, layout)).Code);
    }

    [Fact]
    public void AnOutput_StaysEmptyWhenTheScaledPictureIsTooLarge() {
        var output = new ArrayBufferWriter<byte>();
        Assert.Throws<MermaidException>(() => Built().WritePng(output, scale: 8, layout: new() { Security = new() { MaxRasterPixels = 100_000 } }));
        Assert.Equal(0, output.WrittenCount);
    }

    [Fact]
    public void TheSizeSaidBefore_IsTheSizeDrawn() {
        PixelScene scene = MermaidDiagram.Arrange(Source);
        PixelScene cells = MermaidDiagram.Arrange(Source, new PixelLayoutOptions { Mode = LayoutMode.Cells });
        foreach (float scale in (float[])[0.01f, 0.3f, 1.1f, 1.25f, 2.7f]) {
            var raster = new RasterOptions { Scale = scale };
            foreach (PixelScene of in (PixelScene[])[scene, cells]) {
                Assert.True(of.CanRasterize(out int width, out int height, raster));
                Assert.Equal((width, height), of.GetSize(raster));
                Assert.Equal((width, height), Size(new ImageRenderer().RenderPng(of, new ImageOptions { Raster = raster })));
            }
        }
        Assert.Throws<ArgumentOutOfRangeException>("Scale", () => new ImageRenderer().RenderPng(scene, new ImageOptions { Raster = new() { Scale = 0 } }));
    }

    private static FlowchartBuilder Built() => MermaidDiagram.Flowchart(DiagramDirection.LeftToRight).Node("A", "Cart").Node("B", "Order").Edge("A", "B");

    private static byte[] Written(Action<IBufferWriter<byte>> write) {
        var output = new ArrayBufferWriter<byte>();
        write(output);
        return output.WrittenSpan.ToArray();
    }

    private static (int Width, int Height) Size(byte[] png) => (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
}
