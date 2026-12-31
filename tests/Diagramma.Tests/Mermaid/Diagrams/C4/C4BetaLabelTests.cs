using System.Numerics;
using System.Security.Cryptography;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BetaLabelTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlainMarkupAndEntities_UseVisibleTextAndKeepRawSyntaxSpans(bool modern) {
        const string source = "c4-beta container\nlegend off\nperson user \"A &amp; B\"\ncontainer app \"Service<br>API\" \"<b>Works</b> with <i>data</i>\" \"C#\"\nuser --> app : \"Calls &amp; reads\" \"HTTP &amp; JSON\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.Id == "user" && part.Text == "A & B\n[Person]");
        ScenePart app = Assert.Single(scene.Parts, part => part.Id == "app");
        Assert.Equal("Service\nAPI\n[Container: C#]\nWorks with data", app.Text);
        Assert.Contains("<b>Works</b>", document.Text(app.SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
        Assert.Equal("Calls & reads\n[HTTP & JSON]", edge.Text);
        Assert.Contains(drawing.Labels, label => label.Value == "Works" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "data" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>A written break parts lines and makes no empty one, as in Mermaid 13.0.0; <c>&lt;br&gt;</c> does.</summary>
    [Theory]
    [InlineData("\\n back", "back")]
    [InlineData("a\\n\\nb\\n", "a\nb")]
    [InlineData("a<br>b", "a\nb")]
    [InlineData("a<br><br>b", "a\n\nb")]
    public void WrittenBreaks_MakeNoEmptyLine(string name, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"c4-beta\nlegend off\ncomponent e \"{name}\"");
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.Equal(expected + "\n[Component]", Assert.Single(drawing.Build(size.X, size.Y).Parts, part => part.Id == "e").Text);
    }

    [Theory]
    [InlineData('"')]
    [InlineData('\'')]
    public void ExplicitMarkdown_ReachesSeparateFieldFontsAndRelationshipRuns(char quote) {
        string Text(string value) {
            return string.Concat(quote, "`", value, "`", quote);
        }

        string source = "c4-beta dynamic\nlegend off\nperson user " + Text("*User*")
            + "\ncontainer app " + Text("**Service**") + " " + Text("Handles *requests*") + " " + Text("*C#*")
            + "\n2: user --> app : " + Text("Calls **service**") + " " + Text("*HTTPS*");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.Id == "app" && part.Text == "Service\n[Container: C#]\nHandles requests");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == "2. Calls service\n[HTTPS]");
        Assert.Contains(drawing.Labels, label => label.Value == "User" && (label.Decoration & LabelDecoration.Italic) != 0);
        GeometryLabel technology = Assert.Single(drawing.Labels, label => label.Value == "C#");
        Assert.Equal(10.5f, technology.FontSize);
        Assert.True((technology.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "requests" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "2. Calls service" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "[HTTPS]" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Equal(source, document.SourceText.ToString());
    }

    [Fact]
    public void OrdinaryEmphasis_RemainsLiteralAndEncodedTagsAreNotReparsedAsMarkup() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\nsoftwareSystem app \"**Literal**\" \"&lt;i&gt;raw&lt;/i&gt;\"");
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Equal("**Literal**\n[Software System]\n<i>raw</i>", Assert.Single(scene.Parts).Text);
        GeometryLabel literal = Assert.Single(drawing.Labels, label => label.Value == "<i>raw</i>");
        Assert.Equal(LabelDecoration.None, literal.Decoration & LabelDecoration.Italic);
        Assert.Contains(drawing.Labels, label => label.Value == "**Literal**");
    }

    [Fact]
    public void OtherHtml_IsShownAsWrittenWithOneWarningAcrossRepeatedRenders() {
        // Mermaid 13 shows a tag it does not draw as written, and warns HTML_NOT_RENDERED once.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\nsoftwareSystem app \"App\" \"<span>Retained</span>\"");
        for (int repeat = 0; repeat < 2; repeat++) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Assert.Contains(scene.Parts, part => part.Text.EndsWith("\n<span>Retained</span>", StringComparison.Ordinal));
            Assert.Equal(DiagnosticCode.HtmlNotRendered, Assert.Single(document.Diagnostics.ToArray()).Code);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EquivalentMarkdownAndHtml_ProduceTheSameCpuImageAndVisibleSvg(bool modern) {
        const string prefix = "c4-beta\nlegend off\nsoftwareSystem app \"App\" ";
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene markdown = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + "\"`**Important**`\"", options));
        PixelScene html = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(prefix + "\"<b>Important</b>\"", options));
        var first = new RgbaRaster();
        var second = new RgbaRaster();
        var raster = new RasterOptions { Labels = RasterLabels.Bake };
        markdown.Rasterize(first, raster);
        html.Rasterize(second, raster);
        Assert.Equal((first.Width, first.Height), (second.Width, second.Height));
        Assert.Equal(SHA256.HashData(first.Pixels.Span), SHA256.HashData(second.Pixels.Span));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(markdown, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Important" && (string?)element.Attribute("font-weight") == "bold");
    }

    [Fact]
    public void BoundaryFieldsAndInstances_KeepSeparateRunsAndOriginalMetadata() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta deployment\nlegend off\ndeploymentNode host \"`**Host**`\" \"`Region *EU*`\" \"`*Linux*`\" instances '`**3**`' {\ncontainer app \"App\"\n}");
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Group && part.Text == "Host\n[Linux] x3\nRegion EU");
        Assert.Contains(drawing.Labels, label => label.Value == "Linux" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "3" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "EU" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MixedPlainAndStyledEdges_KeepTheirOwnRunsAndSemanticEndpoints() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("c4-beta\nlegend off\nsoftwareSystem a \"A\"\nsoftwareSystem b \"`*B*`\"\nsoftwareSystem c \"C\"\nsoftwareSystem d \"D\"\na --> b : \"First\"\nb --> c : \"`**Styled**`\"\nc --> d : \"Third\"\na --> d : \"`*Italic*`\"");
        Assert.True(C4BetaLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? drawing, out Vector2 size));
        PixelScene scene = drawing.Build(size.X, size.Y);
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(new[] { "First", "Styled", "Third", "Italic" }, edges.Select(edge => edge.Text));
        Assert.Equal(new[] { ("a", "b"), ("b", "c"), ("c", "d"), ("a", "d") }, edges.Select(edge => (scene.Parts[edge.From].Id, scene.Parts[edge.To].Id)));
        Assert.Contains(drawing.Labels, label => label.Value == "Styled" && (label.Decoration & LabelDecoration.Bold) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "Italic" && (label.Decoration & LabelDecoration.Italic) != 0);
        Assert.Contains(drawing.Labels, label => label.Value == "First" && (label.Decoration & (LabelDecoration.Bold | LabelDecoration.Italic)) == LabelDecoration.Bold);
        Assert.Contains(drawing.Labels, label => label.Value == "Third" && (label.Decoration & (LabelDecoration.Bold | LabelDecoration.Italic)) == LabelDecoration.Bold);
    }

    /// <summary>
    /// A relation's <c>[technology]</c> is italic in both C4 languages, a c4-beta relation's description bold too, and its arrowhead
    /// 10 px long and wide (diagram-c4 render/relations.ts, beta/prepare.ts), as 13.0.0 draws them.
    /// </summary>
    [Theory]
    [InlineData("C4Context\nSystem(a, \"A\")\nSystem(b, \"B\")\nRel(a, b, \"Reads\", \"HTTPS\")", false)]
    [InlineData("c4-beta\nlegend off\nsoftwareSystem a \"A\"\nsoftwareSystem b \"B\"\na --> b : \"Reads\" \"HTTPS\"", true)]
    public void Relation_TechnologyIsItalicAndTheHeadIsMermaids(string source, bool bold) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        XElement Text(string value) {
            return Assert.Single(root.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
        }

        Assert.Equal("italic", (string?)Text("[HTTPS]").Attribute("font-style"));
        Assert.Equal(bold ? "bold" : null, (string?)Text("Reads").Attribute("font-weight"));
        XElement head = Assert.Single(root.Descendants(), static element => element.Name.LocalName == "polygon");
        float[] values = [.. ((string)head.Attribute("points")!).Split([' ', ',']).Select(static value => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture))];
        float width = values.Where(static (_, index) => index % 2 == 0).Max() - values.Where(static (_, index) => index % 2 == 0).Min();
        float height = values.Where(static (_, index) => index % 2 == 1).Max() - values.Where(static (_, index) => index % 2 == 1).Min();
        Assert.Equal((10f, 10f), (MathF.Round(width, 1), MathF.Round(height, 1)));
    }
}
