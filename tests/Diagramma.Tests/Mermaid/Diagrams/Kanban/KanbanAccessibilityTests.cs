using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Kanban;

[Collection(SerialImaging.Name)]
public sealed class KanbanAccessibilityTests {
    private const string Items = "  todo[To do]\n    task[Implement]\n  done[Done]\n    shipped[Ship]";

    public static TheoryData<string, bool, bool> Placements() {
        var data = new TheoryData<string, bool, bool>();
        foreach (string placement in new[] { "before", "between", "after", "repeated" }) {
            foreach (bool crlf in new[] { false, true }) {
                foreach (bool modern in new[] { false, true })
                    data.Add(placement, crlf, modern);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Placements))]
    public void AccessibilityStatements_PreserveColumnsCardsAndSource(string placement, bool crlf, bool modern) {
        string body = placement switch {
            "before" => "accTitle: Delivery board\naccDescr: Work queue\n" + Items,
            "between" => "  todo[To do]\n  accTitle: Delivery board\n  accDescr {\n    Work queue\n    Team review\n  }\n    task[Implement]\n  done[Done]\n    shipped[Ship]",
            "after" => Items + "\naccTitle: Delivery board\naccDescr: Work queue",
            _ => "accTitle: Old\naccDescr: Old\n" + Items + "\naccTitle: Delivery board\naccDescr { Work queue }",
        };
        string source = "kanban\n" + body;
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        List<KanbanColumn> columns = All<KanbanColumn>(document);
        Assert.Equal(new[] { "todo", "done" }, columns.Select(column => column.Id.ToString()));
        List<KanbanCard> cards = All<KanbanCard>(document);
        Assert.Equal(new[] { "task", "shipped" }, cards.Select(card => card.Id.ToString()));
        Assert.Equal(new[] { "todo", "done" }, cards.Select(card => card.Owner.Id.ToString()));
        Assert.Equal(new[] { "Delivery board" }, All<AccessibleTitle>(document).TakeLast(1).Select(title => title.Text.ToString()));
        Assert.All(All<AccessibleDescription>(document), description => Assert.Equal(description.Text.ToString(), document.Text(description.TextSpan).ToString()));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        string description = placement == "between" ? "Work queue\nTeam review" : "Work queue";
        Assert.Equal("Delivery board", scene.AccessibleTitle);
        Assert.Equal(description, scene.AccessibleDescription);
        Assert.Equal(new[] { "todo", "task", "done", "shipped" }, scene.Parts.Select(part => part.Id));
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("Delivery board", Assert.Single(svg.Descendants(), element => element.Name.LocalName == "title").Value);
        Assert.Equal(description, Assert.Single(svg.Descendants(), element => element.Name.LocalName == "desc").Value);
        Assert.Equal(new[] { "To do", "Implement", "Done", "Ship" }, svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value));
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("accTitle: Delivery board", "Delivery board", null, false)]
    [InlineData("accTitle: Delivery board", "Delivery board", null, true)]
    [InlineData("accDescr: Work queue", "Empty delivery", "Work queue", false)]
    [InlineData("accDescr: Work queue", "Empty delivery", "Work queue", true)]
    [InlineData("accTitle: Delivery board\naccDescr { Work queue }", "Delivery board", "Work queue", false)]
    [InlineData("accTitle: Delivery board\naccDescr { Work queue }", "Delivery board", "Work queue", true)]
    public void MetadataOnlyBoard_KeepsItsCaptionWithoutInventingColumns(string metadata, string title, string? description, bool modern) {
        using var context = new MermaidParserContext();
        string source = "---\ntitle: Empty delivery\n---\nkanban\n" + metadata;
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Equal(title, scene.AccessibleTitle);
        Assert.Equal(description, scene.AccessibleDescription);
        Assert.Empty(scene.Parts);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("Empty delivery", Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text").Value);
        Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName is "path" or "line" or "circle" or "polygon");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, 1, 2000);
        Assert.InRange(raster.Height, 1, 2000);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MetadataPrefixes_RemainOrdinaryItemIdentifiers(bool crlf) {
        string source = "kanban\n  accTitleCard[Not metadata]\n    accDescrTask[Implement]";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal("accTitleCard", Assert.Single(All<KanbanColumn>(document)).Id.ToString());
        Assert.Equal("accDescrTask", Assert.Single(All<KanbanCard>(document)).Id.ToString());
        Assert.Empty(All<AccessibleTitle>(document));
        Assert.Empty(All<AccessibleDescription>(document));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Null(scene.AccessibleTitle);
        Assert.Null(scene.AccessibleDescription);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnclosedDescription_ReportsItsSourceAndRetainsEarlierItems(bool crlf) {
        string source = "kanban\n" + Items + "\naccDescr { Unclosed";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnclosedDescription, diagnostic.Code);
        Assert.Equal("accDescr { Unclosed", document.Text(diagnostic.Span).ToString());
        Assert.Equal(2, All<KanbanColumn>(document).Count);
        Assert.Equal(2, All<KanbanCard>(document).Count);
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [InlineData("kanban  ")]
    [InlineData("kanban\n")]
    public void HeaderWithNothingAfter_IsAnEmptyDrawing(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        // Mermaid 13 draws an empty canvas; the terminal still has nothing to show.
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.False(document.HasErrors);
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var result = new List<T>();
        foreach (T node in document.Descendants<T>())
            result.Add(node);
        return result;
    }
}
