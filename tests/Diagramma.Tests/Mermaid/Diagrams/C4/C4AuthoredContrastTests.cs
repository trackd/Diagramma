using System.Security.Cryptography;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4AuthoredContrastTests {
    private static (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title);
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, title);
        return (graph, builder, document);
    }
    private static GeometryLabel Text(PixelSceneBuilder builder, string value) => Assert.Single(builder.Labels, label => label.Value == value);

    [Fact]
    public void FillOnlyStyles_PreserveExistingCellInk() {
        TextScene scene = MermaidDiagram.ArrangeText("C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"white\")", new TextLayoutOptions { Width = 100 });
        Assert.NotNull(scene);
        SceneShape shape = Assert.Single(scene.Shapes.ToArray());
        Assert.Equal(0xffffff, shape.Style.Fill.Rgb);
        Assert.Equal(0xffffff, shape.Style.Color.Rgb);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitBoundaryFontColor_WinsOverAutomaticContrast(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "C4Context\nSystem_Boundary(g,\"Group\") {\nSystem(a,\"Child\")\n}\nUpdateElementStyle(g,$fontColor=\"#123456\")\nUpdateElementStyle(g,$bgColor=\"black\")", modern);
        Assert.Equal(0x123456, Text(actual.Builder, "Group").Color);
        Assert.Equal(modern ? C4Palette.IndigoText : 0xffffff, Text(actual.Builder, "Child").Color);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidFontColor_DoesNotBlockAutomaticContrast(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"white\",$fontColor=\"not-a-color\")", modern);
        Assert.Equal(modern ? C4Palette.IndigoText : 0x000000, Text(actual.Builder, "Target").Color);
        Assert.Equal(0xffffff, actual.Graph.Boxes[0].Fill);
        Assert.False(actual.Document.HasErrors);
    }

    public static TheoryData<bool, string, string, int> CardFills() {
        var cases = new TheoryData<bool, string, string, int>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string macro in new[] { "Person", "System", "SystemDb", "SystemQueue" }) {
                cases.Add(modern, macro, "#ffffff", modern ? C4Palette.IndigoText : 0x000000);
                cases.Add(modern, macro, "#000000", 0xffffff);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(CardFills))]
    public void FillOnlyStyles_ChooseTextForTheEffectiveCardFill(bool modern, string macro, string fill, int ink) {
        using var context = new MermaidParserContext();
        string source = $"C4Context\n{macro}(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"{fill}\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, modern);
        Assert.Equal(ink, Text(actual.Builder, "Target").Color);
        Assert.All(actual.Builder.Labels, label => Assert.Equal(ink, label.Color));
        Assert.Equal(fill == "#ffffff" ? 0xffffff : 0, actual.Graph.Boxes[0].Fill);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    public static TheoryData<bool, string, string, int> BoundaryFills() {
        var cases = new TheoryData<bool, string, string, int>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string macro in new[] { "System_Boundary", "Deployment_Node" }) {
                cases.Add(modern, macro, "#000000", 0xffffff);
                cases.Add(modern, macro, "#ffffff", modern ? C4Palette.IndigoText : 0x000000);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(BoundaryFills))]
    public void FilledBoundaries_UseReadableHeadersWithoutChangingChildren(bool modern, string macro, string fill, int ink) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, $"C4Context\n{macro}(g,\"Group\") {{\nSystem(a,\"Child\")\n}}\nUpdateElementStyle(g,$bgColor=\"{fill}\")", modern);
        Assert.Equal(ink, Text(actual.Builder, "Group").Color);
        Assert.Equal(modern ? C4Palette.IndigoText : 0xffffff, Text(actual.Builder, "Child").Color);
        Assert.Equal(C4Palette.Fill(modern, "system", false), actual.Graph.Boxes[1].Fill);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitFontColor_WinsRegardlessOfMacroOrder(bool modern, bool fontFirst) {
        using var context = new MermaidParserContext();
        const string font = "UpdateElementStyle(a,$fontColor=\"#123456\")";
        const string fill = "UpdateElementStyle(a,$bgColor=\"#000000\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "C4Context\nSystem(a,\"Target\")\n" + (fontFirst ? font + "\n" + fill : fill + "\n" + font), modern);
        Assert.Equal(0x123456, Text(actual.Builder, "Target").Color);
        Assert.Equal(0x000000, actual.Graph.Boxes[0].Fill);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RepeatedFillOnlyStyles_UseTheLastValidFill(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "C4Context\nComponent_Ext(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"white\")\nUpdateElementStyle(a,$bgColor=\"black\")", modern);
        Assert.Equal(0x000000, actual.Graph.Boxes[0].Fill);
        Assert.Equal(0xffffff, Text(actual.Builder, "Target").Color);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidFill_DoesNotReplaceTheExistingCardStyle(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"not-a-color\")", modern);
        Assert.Equal(C4Palette.Fill(modern, "system", false), actual.Graph.Boxes[0].Fill);
        Assert.Equal(modern ? C4Palette.IndigoText : 0xffffff, Text(actual.Builder, "Target").Color);
        Assert.False(actual.Document.HasErrors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorderOnlyStyles_PreserveAnEarlierExplicitFontColor(bool modern) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$fontColor=\"#123456\")\nUpdateElementStyle(a,$borderColor=\"red\")", modern);
        Assert.Equal(0x123456, Text(actual.Builder, "Target").Color);
        Assert.Equal(0xff0000, actual.Graph.Boxes[0].Stroke);
        Assert.Equal(C4Palette.Fill(modern, "system", false), actual.Graph.Boxes[0].Fill);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "#ffffff", "#000000")]
    [InlineData(false, "#000000", "#ffffff")]
    [InlineData(true, "#ffffff", "#1f2240")]
    [InlineData(true, "#000000", "#ffffff")]
    public void AutomaticInk_AgreesInSvgAndCpu(bool modern, string fill, string ink) {
        using var context = new MermaidParserContext();
        const string body = "C4Context\nSystem(a,\"Target\")\nUpdateElementStyle(a,$bgColor=\"FILL\",$borderColor=\"#666666\"FONT)";
        string source = body.Replace("FILL", fill, StringComparison.Ordinal).Replace("FONT", "", StringComparison.Ordinal);
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene? automatic = OrNull.Arrange(document, options);
        Assert.NotNull(automatic);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(automatic, new RasterOptions()));
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        Assert.Equal(ink, (string?)label.Attribute("fill"));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene explicitScene = MermaidDiagram.Arrange(body.Replace("FILL", fill, StringComparison.Ordinal).Replace("FONT", ",$fontColor=\"" + ink + "\"", StringComparison.Ordinal), options);
        Assert.NotNull(explicitScene);
        var autoRaster = new RgbaRaster();
        var explicitRaster = new RgbaRaster();
        automatic.Rasterize(autoRaster, new RasterOptions { Labels = RasterLabels.Bake });
        explicitScene.Rasterize(explicitRaster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal((autoRaster.Width, autoRaster.Height), (explicitRaster.Width, explicitRaster.Height));
        Assert.Equal(SHA256.HashData(autoRaster.Pixels.Span), SHA256.HashData(explicitRaster.Pixels.Span));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackgroundStyles_PreserveGeometryAndRelationshipMetadata(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nRel(a,b,\"Calls\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, body, modern);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, body + "\nUpdateElementStyle(a,$bgColor=\"white\")", modern);
        Assert.Equal(baseline.Graph.Graph.Width, actual.Graph.Graph.Width);
        Assert.Equal(baseline.Graph.Graph.Height, actual.Graph.Graph.Height);
        Assert.Equal(baseline.Graph.Graph.Items.ToArray().Select(item => item.Center), actual.Graph.Graph.Items.ToArray().Select(item => item.Center));
        Assert.Equal("Calls", Assert.Single(actual.Graph.Lines).Label);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }
}
