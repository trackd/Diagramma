using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Rendering.Geometry;

public sealed class GeometryImageTests {
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(16_385, 1)]
    [InlineData(4097, 4096)]
    public void Dimensions_RejectInvalidOrExcessiveImagesBeforeUsingTheirMemory(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeometryImage(width, height, ReadOnlyMemory<byte>.Empty));

    [Fact]
    public void Pixels_RetainTheirBorrowedSliceAndRequireExactRgbaLength() {
        byte[] source = [1, 2, 3, 4, 255, 0, 0, 128, 9];
        ReadOnlyMemory<byte> pixels = source.AsMemory(4, 4);
        var image = new GeometryImage(1, 1, pixels);
        Assert.Equal(pixels, image.Pixels);
        Assert.Throws<ArgumentException>(() => new GeometryImage(1, 1, source));
    }

    [Fact]
    public void IntrinsicPixels_KeepRgbaOrderAlphaAndPaintOrder() {
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 0, 255, 255, 255, 255];
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(2, 2, pixels), new(1, 1), new(3, 3));
        var raster = new RgbaRaster();
        builder.Build(4, 4).Rasterize(raster);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(raster, 1, 1));
        Assert.Equal(new byte[] { 0, 255, 0, 128 }, Pixel(raster, 2, 1));
        Assert.Equal(new byte[4], Pixel(raster, 1, 2));
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(raster, 2, 2));
        builder.FillRectangle(new(2, 2), new(3, 3), 0, 0x123456);
        builder.Build(4, 4).Rasterize(raster);
        Assert.Equal(new byte[] { 0x12, 0x34, 0x56, 255 }, Pixel(raster, 2, 2));
    }

    [Fact]
    public void Downsampling_InterpolatesOpaqueColorWithoutLosingOpacity() {
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(2, 1, new byte[] { 255, 0, 0, 255, 0, 0, 255, 255 }), Vector2.Zero, Vector2.One);
        var raster = new RgbaRaster();
        builder.Build(1, 1).Rasterize(raster);
        Assert.Equal(new byte[] { 128, 0, 128, 255 }, Pixel(raster, 0, 0));
    }

    [Fact]
    public void Downsampling_InterpolatesPremultipliedColorWithoutTransparentHalos() {
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(2, 1, new byte[] { 255, 0, 0, 128, 0, 0, 255, 0 }), Vector2.Zero, Vector2.One);
        var raster = new RgbaRaster();
        builder.Build(1, 1).Rasterize(raster);
        Assert.Equal(new byte[] { 255, 0, 0, 64 }, Pixel(raster, 0, 0));
    }

    [Fact]
    public void FractionalBounds_RespectCoverageAndTheCanvasClip() {
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(1, 1, new byte[] { 255, 0, 0, 128 }), new(0.25f), new(1.25f));
        var raster = new RgbaRaster();
        builder.Build(2, 2).Rasterize(raster);
        Assert.Equal(72, Pixel(raster, 0, 0)[3]);
        Assert.Equal(24, Pixel(raster, 1, 0)[3]);
        Assert.Equal(24, Pixel(raster, 0, 1)[3]);
        Assert.Equal(8, Pixel(raster, 1, 1)[3]);
        builder.Clear();
        builder.Image(new GeometryImage(2, 2, new byte[] { 255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255 }), new(-1), new(1));
        builder.Build(1, 1).Rasterize(raster);
        Assert.Equal(new byte[] { 255, 255, 255, 255 }, Pixel(raster, 0, 0));
    }

    [Fact]
    public void Svg_EmbedsExactPngPixelsWithScaledPlacement() {
        byte[] pixels = [255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 0, 255, 255, 255, 255];
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(2, 2, pixels), new(1, 1), new(3, 3));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(builder.Build(4, 4), new RasterOptions { Scale = 2 }));
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement image = Assert.Single(svg.Descendants(ns + "image"));
        Assert.Equal("2", (string?)image.Attribute("x"));
        Assert.Equal("2", (string?)image.Attribute("y"));
        Assert.Equal("4", (string?)image.Attribute("width"));
        Assert.Equal("4", (string?)image.Attribute("height"));
        string href = Assert.IsType<string>((string?)image.Attribute("href"));
        const string prefix = "data:image/png;base64,";
        Assert.StartsWith(prefix, href);
        var png = PngReader.Read(Convert.FromBase64String(href[prefix.Length..]));
        Assert.Equal(2, png.Width);
        Assert.Equal(2, png.Height);
        Assert.Equal(pixels, png.Pixels);
    }

    [Fact]
    public void ReusedScene_DropsImagesAfterItsBuilderIsCleared() {
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(1, 1, new byte[] { 255, 0, 0, 255 }), Vector2.Zero, Vector2.One);
        PixelScene scene = builder.Build(1, 1);
        builder.Clear();
        builder.BuildInto(scene, 1, 1);
        var raster = new RgbaRaster();
        scene.Rasterize(raster);
        Assert.Equal(new byte[4], Pixel(raster, 0, 0));
    }

    [Fact]
    public void LegacyStructSink_FallbackKeepsItsStateAndScaledPixelRuns() {
        var builder = new PixelSceneBuilder();
        builder.Image(new GeometryImage(2, 1, new byte[] { 255, 0, 0, 128, 0, 0, 255, 0 }), new(1, 1), new(3, 2));
        var sink = new LegacySink();
        builder.Build(4, 3).Draw(new RasterOptions { Scale = 2 }, ref sink);
        Assert.Equal(1, sink.Calls);
        Assert.Equal((2f, 2f, 4f, 4f), sink.Bounds);
        Assert.Equal(new RgbaColor(0xff0000, 128), sink.Ink);
    }

    private static byte[] Pixel(RgbaRaster raster, int x, int y) => raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4).ToArray();

    private struct LegacySink : IGeometrySink {
        internal int Calls;
        internal (float, float, float, float) Bounds;
        internal RgbaColor Ink;

        public void FillRectangle(float left, float top, float right, float bottom, RgbaColor ink) {
            Calls++;
            Bounds = (left, top, right, bottom);
            Ink = ink;
        }
        public readonly void BeginFrame(in GeometryFrame frame) { }
        public readonly void FillPolygon(scoped ReadOnlySpan<Vector2> points, RgbaColor ink) { }
        public readonly void FillEllipse(Vector2 center, Vector2 radii, RgbaColor ink) { }
        public readonly void FillRoundedRectangle(float left, float top, float right, float bottom, float radius, RgbaColor ink) { }
        public readonly void FillSector(Vector2 center, Vector2 radii, double start, double sweep, RgbaColor ink) { }
        public readonly void StrokeLine(Vector2 start, Vector2 finish, in GeometryStroke stroke) { }
        public readonly void StrokePolyline(scoped ReadOnlySpan<Vector2> points, bool closed, in GeometryStroke stroke) { }
        public readonly void StrokeBezier(scoped ReadOnlySpan<Vector2> points, in GeometryStroke stroke) { }
        public readonly void StrokeEllipse(Vector2 center, Vector2 radii, in GeometryStroke stroke) { }
        public readonly void StrokeRoundedRectangle(float left, float top, float right, float bottom, float radius, in GeometryStroke stroke) { }
        public readonly void StrokeArc(Vector2 center, Vector2 radii, double start, double sweep, in GeometryStroke stroke) { }
        public readonly void ClearRectangle(float left, float top, float right, float bottom, int background) { }
        public readonly void DrawText(in GeometryText text) { }
        public readonly void DrawLabel(in GeometryLabel label) { }
        public readonly void EndFrame() { }
    }
}
