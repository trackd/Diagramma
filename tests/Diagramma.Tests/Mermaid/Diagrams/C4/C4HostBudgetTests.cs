using System.Globalization;
using System.Text;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4HostBudgetTests {
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };

    private static string Nodes(int count) => "C4Context\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => $"System(n{i}, \"System {i}\")"));

    private static string Nested(int count) {
        var source = new StringBuilder("C4Context\n");
        for (int i = 0; i < count; i++)
            source.AppendLine(CultureInfo.InvariantCulture, $"System_Boundary(g{i}, \"Group {i}\") {{");
        source.AppendLine("System(a, \"Leaf\")");
        for (int i = 0; i < count; i++)
            source.AppendLine("}");
        return source.ToString();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void NodeBudget_IsInclusiveAndCanBeRaisedWithoutReparsing(int count) {
        using var context = new MermaidParserContext();
        string source = Nodes(count);
        MermaidDocument document = context.ParseReused(source);
        int rows = document.NodeCount;
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 3 });
        if (count > 3) {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
            Assert.Equal("System(n3, \"System 3\")", document.Text(diagnostic.Span).ToString());
            scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 4 });
        }
        Assert.NotNull(scene);
        Assert.Equal(count, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(source, document.SourceText);
        Assert.Equal(rows, document.NodeCount);
    }

    [Fact]
    public void Boundaries_ConsumeTheSameNodeBudgetAsTheirMembers() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nested(1));
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxNodes = 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, diagnostic.Code);
        Assert.Equal("System(a, \"Leaf\")", document.Text(diagnostic.Span).ToString());
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxNodes = 2 });
        Assert.NotNull(scene);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EdgeBudget_IncludesZeroAndReportsTheFirstExcessRelationship(int count) {
        using var context = new MermaidParserContext();
        string source = Nodes(2) + "\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => $"Rel(n0, n1, \"Link {i}\")"));
        MermaidDocument document = context.ParseReused(source);
        int budget = count == 0 ? 0 : count - 1;
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxEdges = budget });
        if (count > budget) {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.TooManyEdges, diagnostic.Code);
            Assert.Equal($"Rel(n0, n1, \"Link {budget}\")", document.Text(diagnostic.Span).ToString());
            scene = OrNull.Arrange(document, Options(true) with { MaxEdges = count });
        }
        Assert.NotNull(scene);
        Assert.Equal(count, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.All(scene.Parts.Where(part => part.Kind == ScenePartKind.Edge), part => {
            Assert.Equal(0, part.From);
            Assert.Equal(1, part.To);
        });
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DepthBudget_CountsBoundaryLevelsAndRetainsTheLeaf(int depth) {
        using var context = new MermaidParserContext();
        string source = Nested(depth);
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxDepth = 2 });
        if (depth > 2) {
            Assert.Null(scene);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.NestingTooDeep, diagnostic.Code);
            Assert.StartsWith("System_Boundary(g2,", document.Text(diagnostic.Span).ToString());
            scene = OrNull.Arrange(document, Options(true) with { MaxDepth = depth });
        }
        Assert.NotNull(scene);
        Assert.Equal(depth, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Equal("a", Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Node).Id);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultPixels_RenderMoreThan64Elements(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes(65));
        PixelScene? scene = OrNull.Arrange(document, Options(modern));
        Assert.NotNull(scene);
        Assert.Equal(65, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Contains(scene.Parts, part => part.Id == "n64" && part.Text.Contains("System 64", StringComparison.Ordinal));
        Assert.Contains("System 64", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void DefaultPixels_RenderRelationshipsUpToTheCap() {
        const int Count = C4Layout.MaxRelationships;
        using var context = new MermaidParserContext();
        string source = Nodes(2) + "\n" + string.Join('\n', Enumerable.Range(0, Count).Select(i => $"Rel(n0, n1, \"Link {i}\")"));
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, Options(true));
        Assert.NotNull(scene);
        Assert.Equal(Count, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == $"Link {Count - 1}" && part.From == 0 && part.To == 1);
        // So many relationships are over the 16-megapixel raster: the only warning is RasterTooLarge.
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Code != DiagnosticCode.RasterTooLarge);
        // One more is past C4's own cap, which says why.
        document = context.ParseReused(source + $"\nRel(n0, n1, \"Link {Count}\")");
        Assert.Null(OrNull.Arrange(document, Options(true)));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyEdges, error.Code);
        Assert.Contains("relations", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Elements_ReachMermaidsNodeLimit() {
        Assert.Equal(MermaidLimits.MaxNodes, C4Layout.MaxElements);
        using var context = new MermaidParserContext();
        PixelLayoutOptions options = Options(true) with { MaxNodes = 2 * MermaidLimits.MaxNodes };
        MermaidDocument document = context.ParseReused(Nodes(C4Layout.MaxElements + 1));
        Assert.Null(OrNull.Arrange(document, options));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
        Assert.Contains("At most 10,000 elements", error.Message, StringComparison.Ordinal);
        Assert.Equal($"System(n{C4Layout.MaxElements}, \"System {C4Layout.MaxElements}\")", document.Text(error.Span).ToString());
    }

    [Fact]
    public void DefaultPixels_RenderMoreThanEightBoundaryLevels() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nested(9));
        PixelScene? scene = OrNull.Arrange(document, Options(true));
        Assert.NotNull(scene);
        Assert.Equal(9, scene.Parts.Count(part => part.Kind == ScenePartKind.Group));
        Assert.Single(scene.Parts, part => part.Id == "a");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LongComments_DoNotPreventRenderingTheRetainedDiagram() {
        using var context = new MermaidParserContext();
        string source = Nodes(1) + "\n%% " + new string('x', 32_768);
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, Options(true));
        Assert.NotNull(scene);
        Assert.Single(scene.Parts, part => part.Id == "n0");
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VertexBudget_StillLimitsExpandedPixelGeometry(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Nodes(3));
        Assert.Null(OrNull.Arrange(document, Options(modern) with { MaxVertices = 2 }));
        Assert.Equal(DiagnosticCode.TooManyVertices, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(modern) with { MaxVertices = 3 }));
    }

    [Fact]
    public void PixelBudgets_DoNotChangeLegacyCellLimits() {
        Assert.False(MermaidDiagram.TryArrangeText(Nodes(C4Layout.MaxElements + 1), out _, new TextLayoutOptions { Width = 120 }));
        Assert.False(MermaidDiagram.TryArrangeText(Nested(MermaidLimits.MaxDepth + 1), out _, new TextLayoutOptions { Width = 120 }));
        Assert.False(MermaidDiagram.TryArrangeText(Nodes(1) + "\n%% " + new string('x', SceneParser.MaxCellSourceLength), out _, new TextLayoutOptions { Width = 120 }));
    }

    [Theory]
    [InlineData("source", "65")]
    [InlineData("macro", "65")]
    [InlineData("source", "2147483648")]
    [InlineData("macro", "2147483647")]
    public void RowCountsAbove64_DoNotWrapEarlierThanAuthored(string form, string rows) {
        using var context = new MermaidParserContext();
        string source = form == "source"
            ? "%%{init:{'c4':{'c4ShapeInRow':" + rows + "}}}%%\n" + Nodes(65)
            : Nodes(65) + "\nUpdateLayoutConfig($c4ShapeInRow=\"" + rows + "\")";
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, Options(true), ref title);
        Assert.NotNull(graph);
        Assert.Equal(65, graph.Boxes.Count);
        float top = graph.Graph.Items[0].Top;
        Assert.All(graph.Graph.Items.ToArray(), item => Assert.Equal(top, item.Top));
        Assert.True(graph.Graph.Items[64].Left > graph.Graph.Items[63].Left);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundaryRowCountsAbove64_PreserveOneAuthoredBoundaryRow(bool macro) {
        using var context = new MermaidParserContext();
        string body = "C4Context\n" + string.Join('\n', Enumerable.Range(0, 65)
            .Select(i => $"System_Boundary(g{i}, \"Group {i}\") {{\nSystem(n{i}, \"Node {i}\")\n}}"));
        string source = macro ? body + "\nUpdateLayoutConfig($c4BoundaryInRow=\"65\")"
            : "%%{init:{\"c4\":{\"c4BoundaryInRow\":65}}}%%\n" + body;
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph? graph = C4Layout.Arrange(document, Options(true), ref title);
        Assert.NotNull(graph);
        Assert.Equal(130, graph.Boxes.Count);
        float top = graph.Graph.Items[0].Top;
        for (int i = 0; i < 65; i++) {
            Assert.Equal(top, graph.Graph.Items[i * 2].Top);
            Assert.Equal(i * 2, graph.Boxes[(i * 2) + 1].Parent);
        }
        Assert.True(graph.Graph.Items[128].Left > graph.Graph.Items[126].Left);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("stateDiagram-v2\nstate G {\nA\n}", "stateDiagram-v2\nstate G {\nstate H {\nA\n}\n}", DiagnosticCode.SubgraphTooDeep)]
    [InlineData("classDiagram\nnamespace G {\nclass A\n}", "classDiagram\nnamespace G {\nnamespace H {\nclass A\n}\n}", DiagnosticCode.NestingTooDeep)]
    public void SharedGraphDepth_ChargesContainersAndNotTheirLeaf(string allowed, string rejected, DiagnosticCode expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(allowed);
        PixelScene? scene = OrNull.Arrange(document, Options(true) with { MaxDepth = 1 });
        Assert.NotNull(scene);
        Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group);
        Assert.Single(scene.Parts, part => part.Id == "A");
        Assert.Empty(document.Diagnostics.ToArray());
        document = context.ParseReused(rejected);
        Assert.Null(OrNull.Arrange(document, Options(true) with { MaxDepth = 1 }));
        Assert.Equal(expected, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(true) with { MaxDepth = 2 }));
    }
}
