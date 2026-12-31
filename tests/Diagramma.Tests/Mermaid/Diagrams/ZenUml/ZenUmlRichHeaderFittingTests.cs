using System.Numerics;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlRichHeaderFittingTests {
    [Theory]
    [InlineData("b", false)]
    [InlineData("b", true)]
    [InlineData("i", false)]
    [InlineData("i", true)]
    [InlineData("u", false)]
    [InlineData("u", true)]
    [InlineData("ins", false)]
    [InlineData("ins", true)]
    [InlineData("s", false)]
    [InlineData("s", true)]
    [InlineData("sub", false)]
    [InlineData("sub", true)]
    [InlineData("sup", false)]
    [InlineData("sup", true)]
    public void DenseShortRichHeaders_UseMeasuredImplicitPacking(string tag, bool modern) {
        string declaration = "A as \"<" + tag + ">Alpha</" + tag + ">\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + declaration + "\nB\nC\nD\nE\nF\nG\nH\nA->H: Work");
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        float fitted = MathF.Min(1, 300 / size.X);
        Assert.All(drawing.Labels, label => Assert.True(label.FontSize * fitted >= 8));
        GeometryLabel header = Assert.Single(drawing.Labels, label => label.Value == "Alpha");
        Assert.Equal(ZenUmlFonts.Name(modern) / (tag is "sub" or "sup" ? 1.2f : 1), header.FontSize, 4);
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal(8, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        ScenePart node = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Equal("Alpha", node.Text);
        Assert.Equal(declaration, document.Text(node.SourceSpan!.Value).ToString());
    }

    [Theory]
    [InlineData("b", false)]
    [InlineData("b", true)]
    [InlineData("i", false)]
    [InlineData("i", true)]
    [InlineData("u", false)]
    [InlineData("u", true)]
    [InlineData("ins", false)]
    [InlineData("ins", true)]
    [InlineData("s", false)]
    [InlineData("s", true)]
    [InlineData("sub", false)]
    [InlineData("sub", true)]
    [InlineData("sup", false)]
    [InlineData("sup", true)]
    public void RichHeaderWords_FitNarrowHostsWithoutSplittingOrShrinkingFonts(string tag, bool modern) {
        string declaration = "A as \"<" + tag + ">Authentication gateway</" + tag + ">\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + declaration + "\nB\nC\nD\nE\nA->E: Work");
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Single(drawing.Labels, label => label.Value == "Authentication");
        Assert.Single(drawing.Labels, label => label.Value == "gateway");
        float fitted = MathF.Min(1, 300 / size.X);
        Assert.All(drawing.Labels, label => Assert.True(label.FontSize * fitted >= 8));
        GeometryLabel header = Assert.Single(drawing.Labels, label => label.Value == "Authentication");
        Assert.Equal(ZenUmlFonts.Name(modern) / (tag is "sub" or "sup" ? 1.2f : 1), header.FontSize, 4);
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart node = Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Equal("Authentication gateway", node.Text);
        Assert.Equal(declaration, document.Text(node.SourceSpan!.Value).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CrossRunWords_StayOnOneHeaderRowWithTheirOriginalStyles(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nA as \"Authen<i>tication</i> gateway\"\nB\nC\nD\nE\nA->E: Work");
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel first = Assert.Single(drawing.Labels, label => label.Value == "Authen");
        GeometryLabel second = Assert.Single(drawing.Labels, label => label.Value == "tication");
        Assert.Equal(first.Y, second.Y);
        Assert.Equal(first.X + first.Width, second.X, 3);
        Assert.True(second.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.False(first.Decoration.HasFlag(LabelDecoration.Italic));
        Assert.True(size.X <= 500);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredHeaderWidthsAndActorSpacing_ArePreserved(bool modern) {
        const string source = "%%{init:{\"zenuml\":{\"actorMargin\":100}}}%%\nzenuml\nA as \"<u>Alpha</u>\" 180\nB\nC\nD\nE\nA->E: Work";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        (Vector2 Min, Vector2 Max) a = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "A"));
        (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "B"));
        Assert.Equal(180, a.Max.X - a.Min.X, 3);
        Assert.Equal(100, b.Min.X - a.Max.X, 3);
        Assert.Contains(drawing.Labels, label => label.Value == "Alpha" && label.Decoration.HasFlag(LabelDecoration.Underline));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredWidth_RemainsIntactWhileOtherHeadersUseImplicitPacking(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\nA as \"<u>Alpha</u>\" 180\nB\nC\nD\nE\nA->E: Work");
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Width = 300
        }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        (Vector2 Min, Vector2 Max) a = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "A"));
        (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "B"));
        Assert.Equal(180, a.Max.X - a.Min.X, 3);
        Assert.Equal(50, b.Max.X - b.Min.X, 3);
        ZenUmlFonts.AreWhole(drawing.Labels, modern);
    }

    [Theory]
    [InlineData("group")]
    [InlineData("face")]
    public void RemainingGeometryOptOuts_KeepTheirExistingHeaderMinima(string scenario) {
        const string declarations = "A as \"<u>Alpha</u>\"\nB\nC\nD\nE\n";
        string source = scenario == "group" ? "zenuml\ngroup Services {\n" + declarations + "}\nA->E: Work"
            : "zenuml\n" + declarations + "A->E: Work";
        LabelFont font = scenario == "face" ? new LabelFont { Face = new HeaderFace() } : new LabelFont();
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ZenUmlPixelLayout.Arrange(document, new PixelLayoutOptions { Width = 300, Font = font }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        foreach ((ScenePart part, int index) node in scene.Parts.Select((part, index) => (part, index)).Where(value => value.part.Kind == ScenePartKind.Node)) {
            (Vector2 min, Vector2 max) = scene.PartBounds(node.index);
            Assert.True(max.X - min.X >= 56);
        }
        (Vector2 Min, Vector2 Max) b = scene.PartBounds(scene.Parts.ToList().FindIndex(part => part.Id == "B"));
        Assert.Equal(56, b.Max.X - b.Min.X, 3);
    }

    private sealed class HeaderFace : ILabelFontFace {
        public string Family => "Header context";
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * ((decoration & LabelDecoration.Bold) != 0 ? 0.88f : 0.8f);
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) => coverage.Fill(255);
    }
}
