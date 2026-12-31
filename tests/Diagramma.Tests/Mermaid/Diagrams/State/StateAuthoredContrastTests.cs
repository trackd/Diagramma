using System.Security.Cryptography;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateAuthoredContrastTests {
    private static (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(graph);
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, null);
        return (graph, builder, document);
    }

    private static GeometryLabel Text(PixelSceneBuilder builder, string value) => Assert.Single(builder.Labels, label => label.Value == value);

    public static TheoryData<bool, string, string, int> Fills() {
        var cases = new TheoryData<bool, string, string, int>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string kind in new[] { "ordinary", "described", "composite" }) {
                cases.Add(modern, kind, "#000020", 0xffffff);
                // Mermaid 13 keeps the theme's colors where the theme's text reads, in every family: a composite's title color, a state's text.
                DiagramTheme theme = modern ? DiagramTheme.Default : DiagramTheme.Classic;
                cases.Add(modern, kind, "#ffffff", (kind == "composite" ? theme.Title : theme.NodeText).Rgb);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Fills))]
    public void FillOnlyStyles_ChooseReadableInkForHeadersAndDescriptions(bool modern, string kind, string fill, int ink) {
        using var context = new MermaidParserContext();
        string body = kind switch {
            "composite" => "stateDiagram-v2\nstate Group {\nChild\n}",
            "described" => "stateDiagram-v2\nA: Header\nA: Description\nA --> Other",
            _ => "stateDiagram-v2\nstate \"Target\" as A\nA --> Other",
        };
        string id = kind == "composite" ? "Group" : "A";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, body, modern);
        int other = Text(baseline.Builder, kind == "composite" ? "Child" : "Other").Color.Rgb;
        string source = body + "\nstyle " + id + " fill:" + fill;
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, modern);
        string[] labels = kind switch {
            "composite" => ["Group"],
            "described" => ["Header", "Description"],
            _ => ["Target"],
        };
        foreach (string label in labels)
            Assert.Equal(ink, Text(actual.Builder, label).Color);
        Assert.Equal(other, Text(actual.Builder, kind == "composite" ? "Child" : "Other").Color);
        Assert.Equal(baseline.Graph.Graph.Items.ToArray().Select(item => item.Center), actual.Graph.Graph.Items.ToArray().Select(item => item.Center));
        Assert.Equal(baseline.Graph.Graph.Width, actual.Graph.Graph.Width);
        Assert.Equal(baseline.Graph.Graph.Height, actual.Graph.Graph.Height);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("classDef dark fill:#000020\nA:::dark", 0xffffff)]
    [InlineData("classDef dark fill:#000020\nclass A dark", 0xffffff)]
    [InlineData("classDef dark fill:#000020\nA:::dark\nstyle A fill:white", null)]
    [InlineData("classDef dark fill:#000020,color:#123456\nclass A dark\nstyle A fill:white", 0x123456)]
    [InlineData("style A color:#123456\nstyle A fill:black", 0x123456)]
    [InlineData("style A fill:black\nstyle A color:#123456", 0x123456)]
    public void FinalStyleCascade_PreservesExplicitInkAndUsesTheWinningFill(string styles, int? ink) {
        foreach (bool modern in new[] { false, true }) {
            using var context = new MermaidParserContext();
            (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, "stateDiagram-v2\nstate \"Target\" as A\n" + styles, modern);
            Assert.Equal(ink ?? (modern ? DiagramTheme.Default : DiagramTheme.Classic).NodeText, Text(actual.Builder, "Target").Color);
            Assert.Empty(actual.Document.Diagnostics.ToArray());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorderOnlyStyles_KeepTheExistingThemeInk(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "stateDiagram-v2\nstate \"Target\" as A";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(context, body, modern);
        int ink = Text(baseline.Builder, "Target").Color.Rgb;
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, body + "\nstyle A stroke:red", modern);
        Assert.Equal(ink, Text(actual.Builder, "Target").Color);
        Assert.Equal(0xff0000, actual.Graph.Boxes[0].Stroke);
    }

    [Theory]
    [InlineData(false, "#000020", "#ffffff")]
    [InlineData(true, "#000020", "#ffffff")]
    [InlineData(false, "#ffffff", "#333333")]
    [InlineData(true, "#ffffff", "#1f2240")]
    public void AutomaticInk_MatchesExplicitInkInSvgAndCpu(bool modern, string fill, string ink) {
        const string body = "stateDiagram-v2\nstate \"Target\" as A\nstyle A fill:";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene automatic = MermaidDiagram.Arrange(body + fill, options);
        PixelScene explicitScene = MermaidDiagram.Arrange(body + fill + ",color:" + ink, options);
        Assert.NotNull(automatic);
        Assert.NotNull(explicitScene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(automatic, new RasterOptions()));
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Target");
        Assert.Equal(ink, (string?)label.Attribute("fill"));
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        automatic.Rasterize(actualRaster, new RasterOptions { Labels = RasterLabels.Bake });
        explicitScene.Rasterize(expectedRaster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal((expectedRaster.Width, expectedRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.Equal(SHA256.HashData(expectedRaster.Pixels.Span), SHA256.HashData(actualRaster.Pixels.Span));
    }

    [Fact]
    public void FillOnlyStyles_KeepLegacyCellInk() {
        const string body = "stateDiagram-v2\nA --> B";
        TextScene baseline = MermaidDiagram.ArrangeText(body, new TextLayoutOptions { Width = 120 });
        TextScene actual = MermaidDiagram.ArrangeText(body + "\nstyle A fill:#000020", new TextLayoutOptions { Width = 120 });
        Assert.NotNull(baseline);
        Assert.NotNull(actual);
        SceneShape original = Assert.Single(baseline.Shapes.ToArray(), shape => shape.Id == "A");
        SceneShape styled = Assert.Single(actual.Shapes.ToArray(), shape => shape.Id == "A");
        Assert.Equal(original.Style.Color, styled.Style.Color);
        Assert.Equal(0x000020, styled.Style.Fill.Rgb);
    }

    [Fact]
    public void RepeatedLayout_DoesNotTurnAutomaticInkIntoAnAuthoredOverride() {
        using var context = new MermaidParserContext();
        const string body = "stateDiagram-v2\nA\nstyle A fill:#000020";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) first = Draw(context, body, true);
        string expected = FlatSvg.EncodeToString(first.Builder.Build(first.Graph.Graph.Width, first.Graph.Graph.Height), new RasterOptions());
        MermaidDocument document = first.Document;
        for (int i = 0; i < 3; i++) {
            PixelGraph? graph = StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
            Assert.NotNull(graph);
            var builder = new PixelSceneBuilder();
            graph.Draw(builder, null);
            Assert.Equal(0xffffff, Text(builder, "A").Color);
            Assert.Equal(expected, FlatSvg.EncodeToString(builder.Build(graph.Graph.Width, graph.Graph.Height), new RasterOptions()));
            Assert.Empty(document.Diagnostics.ToArray());
        }
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) changed = Draw(context, body + "\nstyle A fill:white", true);
        Assert.Equal(DiagramTheme.Default.NodeText, Text(changed.Builder, "A").Color);
    }
}
