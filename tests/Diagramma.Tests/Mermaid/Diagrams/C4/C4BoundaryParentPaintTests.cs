using System.Numerics;
using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BoundaryParentPaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovedMembership_MatchesEquivalentLexicalMembershipInSvgCpuAndHitParts(bool modern) {
        const string original = "C4Context\naccTitle: Moved system\nSystem_Boundary(group,\"Group\") {\nSystem(b,\"B\")\n}\nSystem(a,\"A\")\nUpdateElementStyle(a,$parentBoundary=\"group\")\nRel(a,b,\"Uses\")";
        const string equivalent = "C4Context\naccTitle: Moved system\nSystem_Boundary(group,\"Group\") {\nSystem(b,\"B\")\nSystem(a,\"A\")\n}\nRel(a,b,\"Uses\")";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(original);
        PixelScene moved = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene lexical = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(equivalent, options));
        Assert.Equal(SvgEncoder.EncodeToString(lexical, new RasterOptions()), SvgEncoder.EncodeToString(moved, new RasterOptions()));
        var movedRaster = new RgbaRaster();
        var lexicalRaster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake };
        moved.Rasterize(movedRaster, rasterOptions);
        lexical.Rasterize(lexicalRaster, rasterOptions);
        Assert.Equal((lexicalRaster.Width, lexicalRaster.Height), (movedRaster.Width, movedRaster.Height));
        Assert.Equal(SHA256.HashData(lexicalRaster.Pixels.Span), SHA256.HashData(movedRaster.Pixels.Span));
        int child = moved.Parts.ToList().FindIndex(part => part.Id == "a");
        (Vector2 Min, Vector2 Max) bounds = moved.PartBounds(child);
        Assert.Equal(child, moved.HitTest((bounds.Min + bounds.Max) / 2));
        Assert.Equal("System(a,\"A\")", document.Text(moved.Parts[child].SourceSpan!.Value).ToString());
        Assert.Equal("Moved system", moved.AccessibleTitle);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
