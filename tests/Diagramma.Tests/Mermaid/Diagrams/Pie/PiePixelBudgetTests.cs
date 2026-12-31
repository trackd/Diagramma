using System.Globalization;
using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class PiePixelBudgetTests {
    private static string Slices(int count) => "pie\n" + string.Concat(Enumerable.Range(0, count)
        .Select(index => string.Create(CultureInfo.InvariantCulture, $"\"Slice {index}\": 1\n")));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PixelSlices_UseTheHostBudgetAndKeepEveryOriginalSource(bool modern) {
        string source = Slices(40);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, MaxNodes = 40 }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(40, scene.Parts.Count);
        for (int index = 0; index < scene.Parts.Count; index++) {
            ScenePart part = scene.Parts[index];
            string label = string.Create(CultureInfo.InvariantCulture, $"Slice {index}");
            Assert.Equal(label, part.Text);
            Assert.Equal('"' + label + "\": 1", document.Text(part.SourceSpan!.Value).ToString());
        }
        Assert.Contains("Slice 39", new ImageRenderer().RenderSvg(scene), StringComparison.Ordinal);
    }

    [Fact]
    public void PixelSliceBudget_ReportsTheExcessSliceAndRetriesWithMoreRoom() {
        string source = Slices(33);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 32 };
        Assert.Null(OrNull.Arrange(document, options));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
        Assert.Equal("\"Slice 32\": 1", document.Text(diagnostic.Span).ToString());
        Assert.NotNull(MermaidDiagram.Arrange(document, options with { MaxNodes = 33 }));
        Assert.Empty(document.Diagnostics.ToArray());
        document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, options with { MaxNodes = 33 }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void PixelSource_DoesNotInheritTheCellSourceLimit() {
        string source = "pie\n%% " + new string('x', SceneParser.MaxCellSourceLength) + "\n\"Visible\": 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal("Visible", Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Null(OrNull.ArrangeText(document));
        Assert.Equal(DiagnosticCode.SourceTooLarge, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PixelLabelsAndTitles_UseTheDecodedHostBudget(bool title) {
        string label = new('W', 600);
        string source = title ? "pie title " + label + "\n\"Visible\": 1" : "pie\n\"" + label + "\": 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxLabelLength = 600 };
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Null(OrNull.Arrange(document, options with { MaxLabelLength = 599 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Contains(label, document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EntityLabels_CountVisibleCharactersAndKeepTheRawDiagnosticSpan() {
        string raw = string.Concat(Enumerable.Repeat("#87;", 600));
        string source = "pie\n\"" + raw + "\": 1";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxLabelLength = 600 };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(new string('W', 600), Assert.Single(scene.Parts).Text);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Null(OrNull.Arrange(document, options with { MaxLabelLength = 599 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(raw, document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void LongModernTitle_StaysInsideItsExpandedCanvas() {
        string title = new('W', 600);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie title " + title + "\n\"Visible\": 1");
        Assert.True(PieLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }, null, out PixelSceneBuilder? drawing, out Vector2 size));
        GeometryLabel label = Assert.Single(drawing.Labels, label => label.Value == title);
        Assert.InRange(label.Left, 0, size.X);
        Assert.InRange(label.Left + label.Width, 0, size.X);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 3)]
    [InlineData(false, 40)]
    [InlineData(true, 40)]
    public void PercentageLabels_RequireMeasuredRoomWithoutDroppingLegendEntries(bool modern, int count) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Slices(count));
        Assert.True(PieLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic },
            null, out PixelSceneBuilder? drawing, out _));
        Assert.Equal(count, drawing.Labels.Count(label => label.Value.StartsWith("Slice ", StringComparison.Ordinal)));
        int shares = drawing.Labels.Count(label => label.Value.EndsWith('%'));
        // Mermaid 13 writes every share; every theme leaves out only those that would run into a neighbour's.
        if (count == 40)
            Assert.InRange(shares, 1, count - 1);
        else
            Assert.Equal(count == 3 ? 3 : 0, shares);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(101)]
    [InlineData(200)]
    public void FilteredSmallSlices_DoNotInventAFullCircleForTheFirstEntry(int count) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Slices(count));
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        var root = System.Xml.Linq.XDocument.Parse(new ImageRenderer().RenderSvg(scene));
        Assert.Equal(count, scene.Parts.Count);
        Assert.Equal(count, root.Descendants().Count(element => element.Name.LocalName == "text" && element.Value.StartsWith("Slice ", StringComparison.Ordinal)));
        Assert.DoesNotContain(root.Descendants(), element => element.Name.LocalName == "path" && element.Attribute("fill") is { Value: not "none" });
        Assert.DoesNotContain(root.Descendants(), element => element.Name.LocalName == "text" && element.Value.EndsWith('%'));
        Assert.True(PieLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out _));
        Assert.DoesNotContain(drawing.Commands, command => command.Kind == PixelCommandKind.FillSector);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
