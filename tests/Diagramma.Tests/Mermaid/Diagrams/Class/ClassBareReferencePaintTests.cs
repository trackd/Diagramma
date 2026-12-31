using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialImaging.Name)]
public sealed class ClassBareReferencePaintTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IgnoredReferencesAndUnresolvedNote_MatchExplicitFloatingNoteSvgCpuAndSource(bool modern) {
        const string prefix = "classDiagram\naccTitle: Reference example\n";
        const string source = prefix + "Ignored~T~\ntitle Inline title\nnote for Ignored \"Note\"\nclass A";
        const string equivalent = prefix + "note \"Note\"\nclass A";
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
        ScenePart note = Assert.Single(actual.Parts, part => part.Kind == ScenePartKind.Note);
        Assert.Equal(-1, note.From);
        Assert.Equal("note for Ignored \"Note\"", document.Text(note.SourceSpan!.Value).ToString());
        Assert.Equal("A", Assert.Single(actual.Parts, part => part.Kind == ScenePartKind.Node).Id);
        Assert.Equal("Reference example", actual.AccessibleTitle);
        Assert.Equal(DiagnosticCode.InvalidNote, Assert.Single(document.Diagnostics.ToArray()).Code);
    }
}
