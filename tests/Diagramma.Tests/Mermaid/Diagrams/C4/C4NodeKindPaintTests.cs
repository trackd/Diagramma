using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4NodeKindPaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyledDeploymentFrame_MatchesEquivalentMacroSvgAndCpuWithoutChangingItsType(bool modern) {
        const string source = "C4Context\nSystem_Boundary(group,\"Group\") {\nSystem(a,\"A\")\n}\nUpdateElementStyle(group,$nodeType=\"nodeL\")";
        const string equivalent = "C4Context\nNode_L(group,\"Group\",\"SYSTEM\") {\nSystem(a,\"A\")\n}";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(equivalent, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake };
        actual.Rasterize(actualRaster, rasterOptions);
        expected.Rasterize(expectedRaster, rasterOptions);
        Assert.Equal((expectedRaster.Width, expectedRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.Equal(SHA256.HashData(expectedRaster.Pixels.Span), SHA256.HashData(actualRaster.Pixels.Span));
        ScenePart group = Assert.Single(actual.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Equal("Group\n[SYSTEM]", group.Text);
        Assert.StartsWith("System_Boundary", document.Text(group.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
