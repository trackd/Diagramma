using System.Numerics;
using Diagramma.Imaging;
using Xunit.Abstractions;

namespace Diagramma.Tests.Rendering.Geometry;

[Collection(SerialAllocations.Name)]
public sealed class GeometryImageAllocationTests(ITestOutputHelper output) {
    [Fact]
    public void NativeRasterDrawing_ReusesCallerBuffersWithoutAllocation() {
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(2, 1, new byte[] { 255, 0, 0, 128, 0, 0, 255, 255 }), Vector2.Zero, new(64, 32));
        PixelScene scene = builder.Build(64, 32);
        var options = new RasterOptions { Background = null };
        var raster = new RgbaRaster();
        long bytes = Allocations.Measure(() => scene.Rasterize(raster, options), warmup: 256);
        Assert.Equal(0, bytes);
    }

    [Fact]
    public void SvgEmbedding_DoesNotAllocatePixelSizedOrBase64StringIntermediates() {
        PixelScene Make(int width, int height) {
            byte[] pixels = new byte[width * height * 4];
            new Random(191).NextBytes(pixels);
            var builder = new PixelSceneBuilder();
            builder.Image(new GeometryImage(width, height, pixels), Vector2.Zero, new(width, height));
            return builder.Build(width, height);
        }
        PixelScene small = Make(2, 1);
        PixelScene large = Make(80, 40);
        var options = new RasterOptions();
        var buffer = new ByteBuffer();
        void Write(PixelScene scene) {
            buffer.Clear();
            SvgEncoder.Encode(buffer, scene, options);
        }
        long first = Allocations.Measure(() => Write(small), warmup: 64);
        long second = Allocations.Measure(() => Write(large), warmup: 64);
        output.WriteLine($"Small image: {first / 32} bytes/encode; larger image: {second / 32} bytes/encode.");
        Assert.Equal(first, second);
        Assert.InRange(first / 32, 1, 2048);
    }
}
