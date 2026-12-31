using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

[Collection(SerialImaging.Name)]
public sealed class WardleyWidthExportTests {
    [Theory]
    [InlineData(false, 300)]
    [InlineData(false, 600)]
    [InlineData(true, 300)]
    [InlineData(true, 600)]
    public void FittedMaps_RetainSvgCaptionsCpuTitleInkAndNodeHitOwnership(bool modern, int width) {
        const string source = "wardley-beta\ntitle Tea\nanchor User [0.95, 0.63]\ncomponent Tea [0.79, 0.61]\ncomponent Kettle [0.43, 0.35]\nUser -> Tea\nTea -> Kettle";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(WardleyLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace ns = "http://www.w3.org/2000/svg";
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string text = string.Concat(svg.Descendants(ns + "text").Select(label => label.Value.Replace(" ", "", StringComparison.Ordinal)));
        foreach (string value in new[] { "Tea", "User", "Kettle", "Genesis", "CustomBuilt", "Product", "Commodity", "Visibility", "Evolution" })
            Assert.Contains(value, text);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, width / 2, width + 1);
        GeometryLabel title = Assert.Single(builder.Labels, label => label.Value == "Tea" && label.FontSize > (modern ? 11 : 12));
        int left = Math.Clamp((int)MathF.Floor(title.Left), 0, raster.Width - 1);
        int right = Math.Clamp((int)MathF.Ceiling(title.Left + title.Width), left + 1, raster.Width);
        int top = Math.Clamp((int)MathF.Floor(title.Y - (title.LineHeight / 2)), 0, raster.Height - 1);
        int bottom = Math.Clamp((int)MathF.Ceiling(title.Y + (title.LineHeight / 2)), top + 1, raster.Height);
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        bool ink = false;
        for (int y = top; y < bottom && !ink; y++) {
            for (int x = left; x < right && !ink; x++)
                ink = !pixels.Slice(((y * raster.Width) + x) * 4, 4).SequenceEqual(pixels[..4]);
        }

        Assert.True(ink, "The title region contains CPU glyph ink; no map geometry is drawn there.");
        GeometryLabel kettle = Assert.Single(builder.Labels, label => label.Value == "Kettle");
        int hit = scene.HitTest(new Vector2(kettle.Left + (kettle.Width / 2), kettle.Y), 1);
        Assert.InRange(hit, 0, scene.Parts.Count - 1);
        Assert.Equal("Kettle", scene.Parts[hit].Id);
        SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
        Assert.Equal("component Kettle [0.43, 0.35]", source.Substring(span.Start, span.Length));
    }
}
