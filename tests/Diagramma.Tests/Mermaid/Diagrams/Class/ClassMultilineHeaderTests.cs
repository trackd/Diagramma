using System.Numerics;
using System.Security.Cryptography;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialImaging.Name)]
public sealed class ClassMultilineHeaderTests {
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void MultilineHeaders_DrawEachLineOnceAndKeepMembersInTheirCompartments(bool rich, bool members, bool modern) {
        string label = rich ? "`**First**<br/>Second`" : "First<br/>Second";
        string source = "classDiagram\nclass A[\"" + label + "\"]" + (members ? " {\nfield\n+run()\n}" : "");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(modern)));
        PixelGraph.Box box = Assert.Single(graph.Boxes);
        Assert.Equal(new[] { "First", "Second" }, box.Text.Lines.ToArray().Select(line => line.Text));
        if (members) {
            Assert.Equal(2, box.Sections.Count);
            Assert.Equal("field", Assert.Single(Assert.Single(box.Sections[0])));
            Assert.Equal("+run()", Assert.Single(Assert.Single(box.Sections[1])));
        }
        else {
            Assert.All(box.Sections, Assert.Empty);
        }
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null);
        Assert.Single(builder.Labels, line => line.Value == "First");
        Assert.Single(builder.Labels, line => line.Value == "Second");
        Assert.Equal(members ? 4 : 2, builder.Labels.Count);
        foreach (GeometryLabel line in builder.Labels) {
            Assert.InRange(line.Left, -0.1f, size.X);
            Assert.InRange(line.Left + line.Width, 0, size.X + 0.1f);
            Assert.InRange(line.Y - (line.LineHeight / 2), -0.1f, size.Y);
            Assert.InRange(line.Y + (line.LineHeight / 2), 0, size.Y + 0.1f);
        }
        Assert.Equal("First\nSecond" + (members ? "\nfield\n+run()" : ""), Assert.Single(builder.Build(size.X, size.Y).Parts).Text);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("class A~T~", "First\nSecond")]
    [InlineData("class A[\"Short\"]", "Short")]
    [InlineData("class A[\"One<br/>Two<br/>Three\"]", "One\nTwo\nThree")]
    public void HeaderReplacement_RecountsLinesWithoutStealingExistingMembers(string replacement, string expected) {
        string source = "classDiagram\nclass A[\"First<br/>Second\"] {\nfield\n}\n" + replacement + "\nA : +run()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (bool modern in new[] { false, true }) {
            PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(modern)));
            PixelGraph.Box box = Assert.Single(graph.Boxes);
            Assert.Equal(expected, string.Join('\n', box.Text.Lines.ToArray().Select(line => line.Text)));
            Assert.Equal("field", Assert.Single(Assert.Single(box.Sections[0])));
            Assert.Equal("+run()", Assert.Single(Assert.Single(box.Sections[1])));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("A~T~ : +run()", "First\nSecond")]
    [InlineData("A~T~ --> B", "First\nSecond")]
    [InlineData("<<service>> A~T~", "«service»\nFirst\nSecond")]
    public void LaterGenericMentions_KeepFirstMentionHeaderAndMembers(string statement, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"First<br/>Second\"] {\nfield\n}\n" + statement);
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(true)));
        PixelGraph.Box box = Assert.Single(graph.Boxes, item => item.Id == "A");
        Assert.Equal(expected, string.Join('\n', box.Text.Lines.ToArray().Select(line => line.Text)));
        Assert.Equal("field", Assert.Single(Assert.Single(box.Sections[0])));
        Assert.DoesNotContain(box.Sections.SelectMany(section => section).SelectMany(row => row), text => text is "First" or "Second");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Annotations_PreserveMultilineHeaderOwnership(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"First<br/>Second\"] {\nfield\n+run()\n}\n<<service>> A");
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(modern)));
        PixelGraph.Box box = Assert.Single(graph.Boxes);
        Assert.Equal(new[] { "«service»", "First", "Second" }, box.Text.Lines.ToArray().Select(line => line.Text));
        Assert.Equal("field", Assert.Single(Assert.Single(box.Sections[0])));
        Assert.Equal("+run()", Assert.Single(Assert.Single(box.Sections[1])));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultilineHeaderPaint_MatchesExplicitHeaderAndMemberCompartments(bool modern) {
        PixelLayoutOptions options = Options(modern);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nclass A[\"First<br/>Second\"] {\nfield\n+run()\n}");
        PixelGraph actual = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, options));
        var expectedNode = new GraphLayout.Node("A") {
            Shape = ShapeKind.Class,
            Label = "First\nSecond\nfield\n+run()",
            HeaderLines = 2,
            // Hold paint roles fixed: this comparison isolates header/member ownership.
            Style = Assert.Single(actual.Boxes).Style,
        };
        PixelGraph expected = Assert.IsType<PixelGraph>(PixelGraph.Arrange([expectedNode], [], [], "TD", options, classDiagram: true));
        static PixelScene Scene(PixelGraph graph) {
            var builder = new PixelSceneBuilder();
            Vector2 size = graph.Draw(builder, null);
            return builder.Build(size.X, size.Y);
        }
        PixelScene actualScene = Scene(actual);
        PixelScene expectedScene = Scene(expected);
        var svg = System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(actualScene, new RasterOptions()));
        Assert.Equal(new[] { "First", "Second", "field", "+run()" }, svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        var actualRaster = new RgbaRaster();
        var expectedRaster = new RgbaRaster();
        var rasterOptions = new RasterOptions { Labels = RasterLabels.Bake };
        actualScene.Rasterize(actualRaster, rasterOptions);
        expectedScene.Rasterize(expectedRaster, rasterOptions);
        Assert.Equal((expectedRaster.Width, expectedRaster.Height), (actualRaster.Width, actualRaster.Height));
        Assert.Equal(SHA256.HashData(expectedRaster.Pixels.Span), SHA256.HashData(actualRaster.Pixels.Span));
    }

    [Theory]
    [InlineData("classDiagram\n  class `This\n  Title\n  Has` {\n  +String also\n  +go()\n  }", "This\nTitle\nHas", 2)]
    [InlineData("classDiagram\r\n  namespace N {\r\n  class `Two\r\n  Lines` {\r\n  +String also\r\n  }\r\n  }", "Two\nLines", 1)]
    [InlineData("classDiagram\n  Animal <|-- `Du\n  ck`\n  class `Du\n  ck` {\n  +swim()\n  }", "Du\nck", 1)]
    [InlineData("classDiagram\n  class `Many\n  Lines` {\n  +x\n  }\n  <<Interface>> `Many\n  Lines`", "«Interface»\nMany\nLines", 1)]
    public void BacktickNamesOverLines_AreOneClassWithATitleLinePerLine(string source, string title, int members) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (bool modern in new[] { false, true }) {
            PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(modern)));
            PixelGraph.Box box = Assert.Single(graph.Boxes, box => !box.IsCluster && box.Text.Lines.Count > 1);
            Assert.Equal(title, string.Join('\n', box.Text.Lines.ToArray().Select(line => line.Text)));
            Assert.Equal(members, box.Sections.Sum(section => section.Count));
        }
    }

    [Fact]
    public void QuotedTextOverLines_KeepsTheStatementWhole() {
        const string source = "classDiagram\nclass A[\"This has\n  a newline!\"]\nA \"fa:fa-bell 1\" --> \"fal:fa-circle-check *\" B : uses\nnote for A \"one\n  two\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.DoesNotContain(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        PixelGraph graph = Assert.IsType<PixelGraph>(ClassLayout.Arrange(document, Options(false)));
        Assert.Contains(graph.Boxes, box => string.Join('\n', box.Text.Lines.ToArray().Select(line => line.Text)) == "This has\na newline!");
    }

    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
}
