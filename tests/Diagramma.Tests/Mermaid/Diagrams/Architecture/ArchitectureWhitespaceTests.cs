namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureWhitespaceTests {
    [Theory]
    [InlineData("\t")]
    [InlineData(" \t ")]
    public void DeclarationSeparators_KeepParentsIdsAndOriginalSpans(string separator) {
        string source = "architecture-beta\ngroup" + separator + "g(cloud)[Cloud]\nservice" + separator + "a(server)[API]" + separator + "in" + separator + "g\njunction" + separator + "j" + separator + "in" + separator + "g\na:R -- L:j";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var services = new List<ArchitectureService>();
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>())
            services.Add(service);
        ArchitectureService item = Assert.Single(services);
        Assert.Equal("a", item.Id.ToString());
        Assert.Equal("g", item.Parent.ToString());
        Assert.Equal("a", document.Text(item.IdSpan).ToString());
        Assert.Equal("g", document.Text(item.ParentSpan).ToString());
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            ScenePart node = Assert.Single(scene.Parts, part => part.Id == "a");
            Assert.Equal("service" + separator + "a(server)[API]" + separator + "in" + separator + "g", document.Text(node.SourceSpan!.Value).ToString());
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("row", "\t")]
    [InlineData("column", "\t")]
    [InlineData("row", " \t ")]
    [InlineData("column", "  ")]
    public void AlignmentSeparators_PreserveTheAuthoredAxisAndRenderedPositions(string axis, string separator) {
        const string declarations = "architecture-beta\nservice a[API]\nservice b[Data]\n";
        string source = declarations + "align" + separator + axis + separator + "a" + separator + "b";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene expected = MermaidDiagram.Arrange(declarations + "align " + axis + " a b", options);
        var renderer = new ImageRenderer();
        Assert.Equal(renderer.RenderSvg(expected), renderer.RenderSvg(scene));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("align\trow\ta\ta")]
    [InlineData("align\tcolumn\ta\tmissing")]
    [InlineData("align\trow\ta")]
    [InlineData("align\trows\ta\tb")]
    [InlineData("serviceX\tbad")]
    [InlineData("grouping\tbad")]
    [InlineData("junctionX\tbad")]
    public void InvalidStatements_StillReportOnceAndKeepTheFollowingService(string statement) {
        string source = "architecture-beta\nservice a\nservice b\n" + statement + "\nservice recovered";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        Assert.Single(document.Diagnostics.ToArray());
        var ids = new List<string>();
        foreach (ArchitectureService service in document.Descendants<ArchitectureService>())
            ids.Add(service.Id.ToString());
        Assert.Contains("recovered", ids);
    }

    [Fact]
    public void WarmedDeclarationParsing_AllocatesNoKeywordOrParentText() {
        const string source = "architecture-beta\ngroup\tg\nservice\ta(server)[API]\tin\tg\njunction\tj\tin\tg\na:R -- L:j";
        using var context = new MermaidParserContext();
        for (int index = 0; index < 5; index++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }

    [Fact]
    public void AlignmentSeparators_AddNoAllocationToExistingValidation() {
        const string declarations = "architecture-beta\nservice a\nservice b\n";
        using var context = new MermaidParserContext();
        string ordinary = declarations + "align row a b";
        string tabs = declarations + "align\trow\ta\tb";
        for (int index = 0; index < 5; index++) {
            Assert.False(context.ParseReused(ordinary).HasErrors);
            Assert.False(context.ParseReused(tabs).HasErrors);
        }
        Assert.Equal(Allocations.Measure(() => context.ParseReused(ordinary)), Allocations.Measure(() => context.ParseReused(tabs)));
    }
}
