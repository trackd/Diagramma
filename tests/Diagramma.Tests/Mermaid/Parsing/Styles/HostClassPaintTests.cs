using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

[Collection(SerialImaging.Name)]
public sealed class HostClassPaintTests {
    [Theory]
    [InlineData("mindmap", false)]
    [InlineData("mindmap", true)]
    [InlineData("kanban", false)]
    [InlineData("kanban", true)]
    public void ResolvedClassFill_IsPaintedInSvgAndCpu(string family, bool modern) {
        string source = family == "mindmap" ? "mindmap\nroot[Root]\n  a[Alpha]\n  :::accent"
            : "kanban\n  todo[To do]\n    a[Alpha]\n    :::accent";
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, ClassResolver = new Resolver(),
        }));
        Assert.Contains("fill=\"#2468ac\"", SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int filled = 0;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4) {
            if (pixels[i] == 0x24 && pixels[i + 1] == 0x68 && pixels[i + 2] == 0xac && pixels[i + 3] == 255)
                filled++;
        }
        Assert.True(filled > 100);
    }

    private sealed class Resolver : IDiagramClassResolver {
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = new() { Fill = TextColor.FromRgb(0x2468ac) };
            return name.SequenceEqual("accent");
        }
    }
}
