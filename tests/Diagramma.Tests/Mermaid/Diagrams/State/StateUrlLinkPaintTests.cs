using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateUrlLinkPaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StateUrlLinks_AddInteractiveMetadataWithoutChangingCpuInkOrGeometry(bool modern) {
        const string body = "stateDiagram-v2\nA --> B";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        var plain = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, options));
        var linked = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body + "\nclick A \"https://example.test/a\" \"Details\"", options));
        Assert.Equal(plain.GetSize(), linked.GetSize());
        Assert.Equal(plain.Parts.Count, linked.Parts.Count);
        for (int i = 0; i < plain.Parts.Count; i++)
            Assert.Equal(plain.PartBounds(i), linked.PartBounds(i));
        var renderer = new ImageRenderer();
        var image = new ImageOptions { Compression = PngCompression.Stored, Raster = new RasterOptions { Labels = RasterLabels.Bake } };
        Assert.Equal(renderer.RenderPng(plain, image), renderer.RenderPng(linked, image));
        Assert.NotNull(Assert.Single(linked.Parts, part => part.Id == "A").Link);
    }
}
