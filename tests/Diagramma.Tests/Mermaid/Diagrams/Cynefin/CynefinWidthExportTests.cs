using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

[Collection(SerialImaging.Name)]
public sealed class CynefinWidthExportTests {
    [Theory]
    [InlineData(300)]
    [InlineData(600)]
    public void FittedFramework_RetainsSvgTextCpuTitleInkAndItemSourceHits(int width) {
        const string source = "cynefin-beta\ntitle Work\ncomplex \"Discovery\"\ncomplicated \"Tuning\"\ncomplex --> complicated: \"Learn\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.True(CynefinLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        XNamespace ns = "http://www.w3.org/2000/svg";
        string[] labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants(ns + "text").Select(label => label.Value).ToArray();
        foreach (string value in new[] { "Work", "Complex", "Complicated", "Clear", "Chaotic", "Confusion", "Discovery", "Tuning", "Learn" })
            Assert.Contains(value, labels);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, width / 2, width + 1);
        GeometryLabel title = Assert.Single(builder.Labels, label => label.Value == "Work");
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        bool ink = false;
        for (int y = Math.Max(0, (int)(title.Y - (title.LineHeight / 2))); y < Math.Min(raster.Height, title.Y + (title.LineHeight / 2)) && !ink; y++) {
            for (int x = Math.Max(0, (int)title.Left); x < Math.Min(raster.Width, title.Left + title.Width) && !ink; x++)
                ink = !pixels.Slice(((y * raster.Width) + x) * 4, 4).SequenceEqual(pixels[..4]);
        }

        Assert.True(ink, "The reserved title area contains real CPU glyph ink.");
        GeometryLabel tuning = Assert.Single(builder.Labels, label => label.Value == "Tuning");
        int hit = scene.HitTest(new Vector2(tuning.Left + (tuning.Width / 2), tuning.Y), 0);
        Assert.InRange(hit, 0, scene.Parts.Count - 1);
        Assert.Equal("Tuning", scene.Parts[hit].Text);
        SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
        Assert.Contains("Tuning", source.Substring(span.Start, span.Length));
    }
}
