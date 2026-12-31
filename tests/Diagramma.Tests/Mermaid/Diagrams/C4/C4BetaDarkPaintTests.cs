using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BetaDarkPaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DarkRoleText_ReachesCpuGlyphsAndOriginalNodeHits(bool modern) {
        const string source = "%%{init:{\"theme\":\"dark\"}}%%\nc4-beta\nlegend off\nperson user \"User\"\ncontainer api \"API\"\nuser --> api : \"Uses\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        LayoutSettings effective = ThemeReader.Apply(document, options);
        Assert.True(C4BetaLayout.Arrange(document, effective, null, out PixelSceneBuilder? builder, out _));
        GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == "User");
        Assert.Equal(0x449ff4, label.Color);
        int hit = scene.HitTest(new Vector2(label.Left + (label.Width / 2), label.Y), 0);
        Assert.InRange(hit, 0, scene.Parts.Count - 1);
        Assert.Equal("user", scene.Parts[hit].Id);
        SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
        Assert.Equal("person user \"User\"", source.Substring(span.Start, span.Length));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        bool found = false;
        for (int y = Math.Max(0, (int)(label.Y - (label.LineHeight / 2))); y < Math.Min(raster.Height, label.Y + (label.LineHeight / 2)) && !found; y++) {
            for (int x = Math.Max(0, (int)label.Left); x < Math.Min(raster.Width, label.Left + label.Width) && !found; x++) {
                ReadOnlySpan<byte> pixel = pixels.Slice(((y * raster.Width) + x) * 4, 4);
                found = pixel[0] == 0x44 && pixel[1] == 0x9f && pixel[2] == 0xf4;
            }
        }

        Assert.True(found, "CPU glyph ink must contain the resolved dark-role color.");
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
