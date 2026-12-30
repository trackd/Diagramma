using System.Globalization;
using System.Numerics;
using System.Text;
using Diagramma.Layout;
using Diagramma.Layout.Pixels;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Layout.Pixels.Layered;

/// <summary>A graph past its vertex limit is drawn as Mermaid 13 draws one: the longest edges without bends, instead of not at all.</summary>
public sealed class LayeredBudgetTests {
    private static readonly LayeredSpacing Spacing = new(40, 50, 10, 8, 200_000);

    /// <summary>A chain of ten boxes and three edges past 8, 7 and 7 of them.</summary>
    private static LayeredGraph Chain() {
        var graph = new LayeredGraph { Stepped = true };
        for (int i = 0; i < 10; i++)
            graph.AddNode(60, 40);
        for (int i = 1; i < 10; i++)
            graph.AddEdge(i - 1, i);
        graph.AddEdge(0, 8);
        graph.AddEdge(0, 9);
        graph.AddEdge(1, 9);
        return graph;
    }

    [Fact]
    public void AtTheLimit_NothingGoesStraight() {
        LayeredGraph free = Chain(), limited = Chain();
        Assert.True(free.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(32, free.Vertices);
        Assert.True(limited.Arrange(FlowDirection.Down, Spacing with { MaxVertices = 32 }));
        Assert.Equal(0, limited.Simplified);
        for (int e = 0; e < free.Edges.Length; e++)
            Assert.Equal(free.Route(e).ToArray(), limited.Route(e).ToArray());
    }

    [Theory]
    [InlineData(31, "10")]
    // Of two equally long edges, the one written first.
    [InlineData(26, "9 10")]
    [InlineData(10, "9 10 11")]
    public void PastTheLimit_TheLongestGoStraight(int most, string straight) {
        LayeredGraph graph = Chain();
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing with { MaxVertices = most }));
        var found = new List<int>();
        for (int e = 0; e < graph.Edges.Length; e++) {
            if (graph.Edges[e].Simplified) {
                found.Add(e);
                Vector2[] route = graph.Route(e).ToArray();
                Assert.Equal(2, route.Length);
                Assert.Equal(graph.Items[graph.Edges[e].From].Bottom, route[0].Y, 2);
                Assert.Equal(graph.Items[graph.Edges[e].To].Top, route[1].Y, 2);
            }
        }
        Assert.Equal(straight, string.Join(' ', found));
        Assert.Equal(found.Count, graph.Simplified);
        Assert.InRange(graph.Vertices, 10, most);
    }

    [Fact]
    public void MoreBoxesThanTheLimit_AreNotDrawn() =>
        Assert.False(Chain().Arrange(FlowDirection.Down, Spacing with { MaxVertices = 9 }));

    /// <summary>Every border an edge crosses costs a port: past the limit it runs between the groups around its ends.</summary>
    [Fact]
    public void PortsRunOutBeforeBends_LaterEdgesEndAtTheGroups() {
        LayeredGraph graph = Nested();
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing with { MaxVertices = 16 }));
        // Five boxes and groups leave room for 11, and half of it for ports: one edge of three borders keeps its own.
        Assert.Equal([3, 0, 0, 0], graph.Edges.ToArray().Select(edge => edge.From));
        Assert.Equal(3, graph.Simplified);
        Assert.True(graph.Route(3).Length >= 2);

        graph = Nested();
        Assert.True(graph.Arrange(FlowDirection.Down, Spacing));
        Assert.Equal(0, graph.Simplified);

        static LayeredGraph Nested() {
            var graph = new LayeredGraph { Stepped = true };
            int outer = graph.AddCluster(new(8, 8, 8, 8), 0), middle = graph.AddCluster(new(8, 8, 8, 8), 0, null, outer);
            int inner = graph.AddCluster(new(8, 8, 8, 8), 0, null, middle);
            int from = graph.AddNode(60, 40, inner), to = graph.AddNode(60, 40);
            for (int e = 0; e < 4; e++)
                graph.AddEdge(from, to);
            return graph;
        }
    }

    /// <summary>Mermaid 13 draws all of these: 10,000 boxes and 5,000 edges (4,000 for the types whose limit that is).</summary>
    [Theory]
    [InlineData("flowchart TB", " --> ", 5000)]
    [InlineData("stateDiagram-v2", " --> ", 5000)]
    [InlineData("classDiagram", " --> ", 5000)]
    [InlineData("erDiagram", " ||--o{ ", 4000)]
    [InlineData("requirementDiagram", " - traces -> ", 4000)]
    [InlineData("usecase-beta", " --> ", 5000)]
    [InlineData("agentflow-beta", " --> ", 4000)]
    public void EveryType_DrawsAtMermaidsLimits(string header, string link, int edges) {
        // Most links pass hundreds of ranks, so their bends pass the limit; then few do, among as many boxes as there may be.
        Draw(boxes: 1000, straight: true);
        Draw(boxes: 10_000, straight: false);

        void Draw(int boxes, bool straight) {
            var source = new StringBuilder(header).Append('\n');
            if (header[0] == 'r') {
                for (int i = 0; i < boxes; i++)
                    source.Append("requirement n").Append(i).Append(" {\n}\n");
            }
            for (int i = 0; i < edges; i++) {
                (int from, int to) = i < boxes - 1 ? (i, i + 1) : (i * 7919 % boxes, i * 104_729 % boxes);
                source.Append('n').Append(Math.Min(from, to)).Append(link).Append('n').Append(Math.Max(from, to)).Append(header[0] == 'e' ? " : r\n" : "\n");
            }
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source.ToString());
            Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            Diagnostic[] warnings = [.. document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes)];
            Assert.Equal(straight ? 1 : 0, warnings.Length);
            Assert.All(warnings, warning => Assert.Matches("^[0-9]+ edges are drawn straight", warning.Message));
        }
    }

    /// <summary>The types whose layout goes through the engine another way: C4 beta by its own layout, architecture where <c>layout</c> asks for it.</summary>
    [Theory]
    [InlineData("c4-beta container", "container n{0} \"N{0}\"", "n{0} --> n{1}")]
    [InlineData("---\nconfig:\n  layout: layered\n---\narchitecture-beta", "service n{0}(server)[N{0}]", "n{0}:B --> T:n{1}")]
    public void LongestLinksStraight_IsSaidOnce(string header, string box, string link) {
        var source = new StringBuilder(header).Append('\n');
        for (int i = 0; i < 9; i++)
            source.AppendFormat(CultureInfo.InvariantCulture, box, i).Append('\n');
        for (int i = 1; i < 9; i++)
            source.AppendFormat(CultureInfo.InvariantCulture, link, i - 1, i).Append('\n');
        source.AppendFormat(CultureInfo.InvariantCulture, link, 0, 7).Append('\n').AppendFormat(CultureInfo.InvariantCulture, link, 0, 8);
        Assert.Empty(Warnings(source.ToString(), 200_000));
        Assert.StartsWith("2 edges are drawn straight", Assert.Single(Warnings(source.ToString(), 9)).Message, StringComparison.Ordinal);
    }

    /// <summary>A tree's edges pass no rank, so nothing in a mindmap (or a JSON diagram) can go straight: it draws with a vertex for each box.</summary>
    [Fact]
    public void Trees_NeedNoMoreVerticesThanBoxes() =>
        Assert.Empty(Warnings("---\nconfig:\n  layout: layered\n---\nmindmap\n root\n  a\n   b\n    c\n  d", 5));

    private static Diagnostic[] Warnings(string source, int vertices) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxVertices = vertices }));
        return [.. document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Code == DiagnosticCode.StraightRoutes)];
    }
}
