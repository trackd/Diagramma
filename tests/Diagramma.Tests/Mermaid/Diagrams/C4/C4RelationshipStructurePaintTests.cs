using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4RelationshipStructurePaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetargetedBidirectionalRelationship_MatchesEquivalentAuthoredSvgCpuAndSourceParts(bool modern) {
        const string body = "C4Context\naccTitle: Updated relationship\nSystem(a,\"A\")\nSystem(b,\"B\")\nSystem(c,\"C\")\n";
        const string source = body + "Rel(a,b,\"Original\")\nUpdateRelStyle(a,b,$from=\"c\",$type=\"birel\",$label=\"Final\")";
        const string equivalent = body + "BiRel(c,b,\"Final\")";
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
        ScenePart edge = Assert.Single(actual.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("c", actual.Parts[edge.From].Id);
        Assert.Equal("b", actual.Parts[edge.To].Id);
        Assert.Equal("Rel(a,b,\"Original\")", document.Text(edge.SourceSpan!.Value).ToString());
        Assert.Equal("Updated relationship", actual.AccessibleTitle);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
