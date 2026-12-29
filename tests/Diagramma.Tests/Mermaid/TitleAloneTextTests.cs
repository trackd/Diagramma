using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid;

/// <summary>What text output draws where there are no boxes, bars or circle to draw but Mermaid 13's text still says something.</summary>
public sealed class TitleAloneTextTests {
    [Theory]
    [InlineData("c4-beta\ntitle Only this")]
    [InlineData("packet\ntitle Only this")]
    [InlineData("pie title Only this")]
    [InlineData("radar-beta title Only this")]
    [InlineData("radar-beta\ngraticule polygon\ntitle Only this")]
    [InlineData("sequenceDiagram\ntitle Only this")]
    [InlineData("treemap\ntitle Only this")]
    [InlineData("zenuml\ntitle Only this")]
    public void TitleOverNothing_IsWrittenAlone(string source) => Assert.Equal("Only this", Draw(source, 80));

    [Theory]
    [InlineData("agentflow-beta")]
    [InlineData("erDiagram")]
    [InlineData("eventmodeling")]
    [InlineData("flowchart LR")]
    [InlineData("packet")]
    [InlineData("pie")]
    [InlineData("radar-beta")]
    [InlineData("requirementDiagram")]
    [InlineData("sequenceDiagram")]
    [InlineData("stateDiagram-v2")]
    [InlineData("treemap")]
    [InlineData("usecase-beta")]
    [InlineData("zenuml")]
    public void FrontMatterTitleOverNothing_IsWrittenAlone(string header) {
        Assert.Equal("Only this", Draw("---\ntitle: Only this\n---\n" + header + "\n", 80));
        Assert.Null(Draw(header + "\n", 80));
    }

    [Theory]
    [InlineData("kanban")]
    [InlineData("treeView-beta")]
    [InlineData("railroad-beta")]
    [InlineData("c4-beta")]
    public void FrontMatterTitle_IsNotWrittenWhereMermaidWritesNothing(string header) =>
        Assert.Null(Draw("---\ntitle: Only this\n---\n" + header + "\n", 80));

    [Fact]
    public void TitleAlone_WrapsAtTheWidth() => Assert.Equal("Only\nthis one", Draw("pie title Only this one", 8)!.Replace(" \n", "\n", StringComparison.Ordinal));

    [Fact]
    public void PieOfZeros_ListsItsSlices() {
        Assert.Equal("■ a: 0 (0%)", Draw("pie showData\n\"a\": 0", 80));
        Assert.Equal("■ a (0%)", Draw("pie\n\"a\": -0", 80));
    }

    [Fact]
    public void TreemapOfZeros_ListsItsItemsWithTheirPaths() =>
        Assert.Equal("1  s\n2  s / a  0\n3  s / b  0\n4  t\n5  t / u\n6  t / u / c  0", Draw("treemap\n\"s\"\n  \"a\": 0\n  \"b\": 0\n\"t\"\n  \"u\"\n    \"c\": 0", 80));

    [Theory]
    [InlineData("pie title Only this")]
    [InlineData("treemap\n\"r\"")]
    public void PixelSceneDrawnFromCells_StaysEmpty(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.Null(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Mode = LayoutMode.Cells }));
    }

    /// <summary>The text without the blanks at line ends and round it, or null when the diagram is refused as empty.</summary>
    private static string? Draw(string source, int width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        if (MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = width }) is { } scene)
            return string.Join('\n', scene.ToText(CellCharset.Unicode).Split('\n').Select(static line => line.TrimEnd())).Trim('\n');
        Assert.Contains(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code == DiagnosticCode.EmptyDiagram);
        return null;
    }
}
