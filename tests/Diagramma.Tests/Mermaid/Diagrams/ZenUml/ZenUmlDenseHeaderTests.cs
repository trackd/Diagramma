using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlDenseHeaderTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryHeaderWords_StayWholeWithinTheConfiguredWrapLimit(bool modern) {
        const string source = "zenuml\nA as \"Authentication gateway\"\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Single(drawing.Labels, label => label.Value == "Authentication");
        Assert.Single(drawing.Labels, label => label.Value == "gateway");
        ZenUmlFonts.AreWhole(drawing.Labels, modern);
        Assert.True(size.X < 450);
    }

    [Fact]
    public void ExplicitWrapLimit_CanStillBreakLongHeaderWordsWithoutLosingTheirSemanticLabel() {
        const string source = "zenuml\nA as \"Authentication gateway\"\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Width = 300, WrapWidth = 80 }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.DoesNotContain(drawing.Labels, label => label.Value == "Authentication");
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("Authentication gateway", Assert.Single(scene.Parts, part => part.Id == "A").Text);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    public void AuthoredWidth_PreservesItsHeaderRoomAndSource(float fontSize) {
        const string source = "zenuml\nA as \"readable\" 180\nB\nC\nD\nE\nF\nA->F: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            Width = 300,
            Font = new LabelFont { Size = fontSize },
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Contains(drawing.Labels, label => label.Value == "readable");
        PixelScene scene = drawing.Build(size.X, size.Y);
        int node = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == "A");
        (Vector2 min, Vector2 max) = scene.PartBounds(node);
        Assert.Equal(180, max.X - min.X, precision: 2);
        Assert.Equal("A as \"readable\" 180", document.Text(scene.Parts[node].SourceSpan!.Value).ToString());
    }

    private static string Source(string name) => name switch {
        "figures" => "zenuml\n@Actor Client\n@Boundary Gateway\n@Control Service\n@Entity Domain\n@Database Store\n@Collections Cache\n@Queue Bus\n@Cloud Remote\nClient->Gateway: Request\nGateway.run(){Service.read(){Domain.load(){Store.find(){Cache.check(){Bus.send(){Remote.read()}}}}}}",
        "created" => "%%{init:{'zenuml':{'showSequenceNumbers':true}}}%%\nzenuml\nClient.run(){"
            + string.Join('\n', Enumerable.Range(0, 14).Select(index => "new \"Record " + index + "\"(id)")) + "}",
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [InlineData("created", false, 600, 15, 15)]
    [InlineData("created", true, 600, 15, 15)]
    public void DenseImplicitHeaders_PreserveReadableFittedTextAndLogicalParts(string name, bool modern, int width, int nodes, int edges) {
        string source = Source(name);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        float scale = MathF.Min(1, width / size.X);
        ZenUmlFonts.AreWhole(drawing.Labels, modern);
        Assert.All(drawing.Labels, label => {
            // Numbers (12 px) are smaller than the texts by themselves; the names' longest words decide the width here.
            float floor = label.FontSize == ZenUmlFonts.Number() ? 6.6f : 8;
            Assert.True(label.FontSize * scale >= floor, "Default headers must not force ordinary fitted text below the readable floor.");
            Assert.True(label.Left >= -0.5f && label.Left + label.Width <= size.X + 0.5f);
        });
        PixelScene scene = drawing.Build(size.X, size.Y, theme: options.DefaultTheme);
        Assert.Equal(nodes, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(edges, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        for (int index = 0; index < scene.Parts.Count; index++) {
            ScenePart part = scene.Parts[index];
            SourceSpan span = Assert.IsType<SourceSpan>(part.SourceSpan);
            Assert.InRange(span.Start, 0, source.Length);
            Assert.InRange(span.End, span.Start, source.Length);
            if (part.Kind == ScenePartKind.Node) {
                (Vector2 min, Vector2 max) = scene.PartBounds(index);
                Assert.Equal(index, scene.HitTest((min + max) / 2, 0));
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FigureHeaders_KeepWholeWordsRatherThanVerticalFragments(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("figures"), ZenUmlParser.Instance);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300,
        }, null, out PixelSceneBuilder? drawing, out _));
        foreach (string word in new[] { "Client", "Gateway", "Service", "Domain", "Store", "Cache", "Bus", "Remote", "@Cloud" })
            Assert.Single(drawing.Labels, label => label.Value == word);
    }
}
