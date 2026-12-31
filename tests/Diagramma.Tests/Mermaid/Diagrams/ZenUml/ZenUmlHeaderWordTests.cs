using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlHeaderWordTests {
    [Theory]
    [InlineData(false, false, 300)]
    [InlineData(true, false, 300)]
    [InlineData(false, true, 300)]
    [InlineData(true, true, 300)]
    [InlineData(false, false, 600)]
    [InlineData(true, false, 600)]
    [InlineData(false, true, 600)]
    [InlineData(true, true, 600)]
    public void HeaderWord_StaysWholeAcrossHostWidthsAndMarkup(bool modern, bool rich, int width) {
        string declaration = "A as \"" + (rich ? "<b>PaymentGateway</b>" : "PaymentGateway") + "\"";
        string source = "zenuml\n" + declaration + "\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = width,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == "PaymentGateway");
        Assert.Equal(ZenUmlFonts.Name(modern), label.FontSize);
        Assert.Equal(rich, (label.Decoration & LabelDecoration.Bold) != 0); // names are normal weight in Mermaid 13
        PixelScene scene = drawing.Build(size.X, size.Y);
        (ScenePart part, int index) node = Assert.Single(scene.Parts.Select((part, index) => (part, index)), item => item.part.Id == "A");
        Assert.Equal("PaymentGateway", node.part.Text);
        Assert.Equal(declaration, document.Text(node.part.SourceSpan!.Value).ToString());
        Assert.Equal(node.index, scene.HitTest(new(label.Left + (label.Width / 2), label.Y), 0));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ConfiguredWrapCap_CanStillBreakLongHeaderWords(bool modern, bool rich) {
        string source = "zenuml\nA as \"" + (rich ? "<b>PaymentGateway</b>" : "PaymentGateway") + "\"\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
            WrapWidth = 80,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.DoesNotContain(drawing.Labels, label => label.Value == "PaymentGateway");
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("PaymentGateway", Assert.Single(scene.Parts, part => part.Id == "A").Text);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 16)]
    [InlineData(false, 24)]
    [InlineData(true, 24)]
    public void AuthoredWidth_HoldsItsMinimumWithoutForcingAWordBreak(bool modern, float fontSize) {
        const string declaration = "A as \"<b>PaymentGateway</b>\" 240";
        const string source = "zenuml\n" + declaration + "\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
            WrapWidth = 320,
            Font = new LabelFont { Size = fontSize },
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Contains(drawing.Labels, label => label.Value == "PaymentGateway" && label.FontSize == ZenUmlFonts.Name(modern, fontSize));
        PixelScene scene = drawing.Build(size.X, size.Y);
        (ScenePart part, int index) node = Assert.Single(scene.Parts.Select((part, index) => (part, index)), item => item.part.Id == "A");
        (Vector2 min, Vector2 max) = scene.PartBounds(node.index);
        Assert.Equal(240, max.X - min.X, precision: 2);
        Assert.Equal(declaration, document.Text(node.part.SourceSpan!.Value).ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void SourceTypography_UsesCurrentMonospaceSizeAndSourceOptOut(bool modern, bool useSource) {
        const string source = "%%{init:{'themeVariables':{'fontSize':'20px','fontFamily':'monospace'}}}%%\nzenuml\nA as \"<b>PaymentGateway</b>\"\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            Theme = useSource ? null : modern ? DiagramTheme.Default : DiagramTheme.Classic,
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 600,
        }, null, out PixelSceneBuilder? drawing, out _));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == "PaymentGateway");
        Assert.Equal(useSource ? 20 : ZenUmlFonts.Name(modern), label.FontSize);
        Assert.Equal(useSource, label.FontFamily.Contains("mono", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NaturalAndGenerousHeaders_KeepExistingGeometry(bool modern) {
        const string source = "zenuml\nA as \"<b>PaymentGateway</b>\"\nB\nC\nD\nE\nA->E: Work";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene generous = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = 2000 }));
        Assert.Equal(SvgEncoder.EncodeToString(natural, new RasterOptions()), SvgEncoder.EncodeToString(generous, new RasterOptions()));
    }
}
